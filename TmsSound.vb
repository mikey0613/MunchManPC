Imports System.IO
Imports System.Media

Public Module TmsSound

    Private Const SampleRate As Integer = 22050
    Private Const TmsClockHz As Double = 111860.8 ' TI-99/4A 3.579545 MHz / 32
    Private CurrentPlayer As SoundPlayer = Nothing

    ' 16-step logarithmic attenuation table (2 dB per step, 0 = max, 15 = off)
    Private ReadOnly VolumeTable As Double() = {
        1.0, 0.794, 0.631, 0.501, 0.398, 0.316, 0.251, 0.2,
        0.158, 0.126, 0.1, 0.079, 0.063, 0.05, 0.04, 0.0
    }

    ''' <summary>
    ''' Plays any TI-99/4A sound list from MunchData.vb without blocking the 60 Hz game loop.
    ''' </summary>
    Public Sub PlaySoundList(soundBytes As Byte(), Optional loopSound As Boolean = False, Optional maxTicks As Integer = 600)
        StopSound()
        If soundBytes Is Nothing OrElse soundBytes.Length = 0 Then Return

        Dim wavStream As MemoryStream = RenderSoundListToWav(soundBytes, maxTicks)
        CurrentPlayer = New SoundPlayer(wavStream)
        If loopSound Then
            CurrentPlayer.PlayLooping()
        Else
            CurrentPlayer.Play()
        End If
    End Sub

    Public Sub StopSound()
        If CurrentPlayer IsNot Nothing Then
            CurrentPlayer.Stop()
            CurrentPlayer.Dispose()
            CurrentPlayer = Nothing
        End If
    End Sub

    ''' <summary>
    ''' Interprets TI SN94624 sound packets into a 22,050 Hz 16-bit PCM WAV MemoryStream.
    ''' </summary>
    Private Function RenderSoundListToWav(list As Byte(), maxTicks As Integer) As MemoryStream
        ' SN94624 chip state: 3 tone channels + 1 noise channel
        Dim freqReg(2) As Integer      ' 10-bit period registers (0..1023)
        Dim volReg(3) As Integer       ' 4-bit attenuation (0..15, 15 = silent)
        For i As Integer = 0 To 3 : volReg(i) = 15 : Next

        Dim noiseControl As Integer = 0
        Dim latchedChan As Integer = 0
        Dim latchedIsVol As Boolean = False

        Dim phase(2) As Double
        Dim noisePhase As Double = 0.0
        Dim lfsr As Integer = &H4000   ' 15-bit TI shift register for white/periodic noise

        Dim pcmSamples As New List(Of Short)(SampleRate * 2)
        Dim samplesPerTick As Integer = SampleRate \ 60

        Dim ptr As Integer = 0
        Dim totalTicks As Integer = 0

        While ptr < list.Length AndAlso totalTicks < maxTicks
            Dim cmdCount As Integer = list(ptr)
            ptr += 1

            ' ByteCount = 0 means loop/jump [00, HighAddr, LowAddr] or end of list
            If cmdCount = 0 Then
                If ptr + 1 < list.Length AndAlso (list(ptr) <> 0 OrElse list(ptr + 1) <> 0) Then
                    Dim targetAddr As Integer = (CInt(list(ptr)) << 8) Or list(ptr + 1)
                    Dim baseAddr As Integer = targetAddr And &HFF00
                    Dim jumpOffset As Integer = targetAddr - baseAddr
                    If jumpOffset >= 0 AndAlso jumpOffset < ptr - 1 Then
                        ptr = jumpOffset
                        Continue While
                    End If
                End If
                Exit While
            End If

            ' Feed register bytes into SN94624
            For b As Integer = 0 To cmdCount - 1
                If ptr >= list.Length Then Exit For
                Dim dataByte As Byte = list(ptr)
                ptr += 1

                If (dataByte And &H80) <> 0 Then
                    ' Latch byte: 1 CC T DDDD
                    latchedChan = (dataByte >> 5) And 3
                    latchedIsVol = ((dataByte And &H10) <> 0)
                    Dim low4 As Integer = dataByte And &HF
                    If latchedIsVol Then
                        volReg(latchedChan) = low4
                    ElseIf latchedChan < 3 Then
                        freqReg(latchedChan) = (freqReg(latchedChan) And &H3F0) Or low4
                    Else
                        noiseControl = low4
                        lfsr = &H4000
                    End If
                Else
                    ' Data byte: 0 0 DDDDDD (upper 6 bits of 10-bit tone period)
                    If Not latchedIsVol AndAlso latchedChan < 3 Then
                        freqReg(latchedChan) = (freqReg(latchedChan) And &HF) Or ((dataByte And &H3F) << 4)
                    End If
                End If
            Next

            If ptr >= list.Length Then Exit While
            Dim durationTicks As Integer = list(ptr)
            ptr += 1
            If durationTicks <= 0 Then Exit While

            ' Synthesize PCM samples for durationTicks (1/60th sec per tick)
            Dim tickCount As Integer = Math.Min(durationTicks, maxTicks - totalTicks)
            totalTicks += tickCount
            Dim sampleCount As Integer = tickCount * samplesPerTick

            For s As Integer = 0 To sampleCount - 1
                Dim mix As Double = 0.0

                ' 3 Square-Wave Tone Channels
                For ch As Integer = 0 To 2
                    If volReg(ch) < 15 AndAlso freqReg(ch) > 0 Then
                        Dim hz As Double = TmsClockHz / freqReg(ch)
                        phase(ch) += hz / SampleRate
                        If phase(ch) >= 1.0 Then phase(ch) -= Math.Floor(phase(ch))
                        Dim wave As Double = If(phase(ch) < 0.5, 1.0, -1.0)
                        mix += wave * VolumeTable(volReg(ch))
                    End If
                Next

                ' Noise Channel (Channel 3)
                If volReg(3) < 15 Then
                    Dim shiftDiv As Integer = 16 << (noiseControl And 3)
                    If (noiseControl And 3) = 3 Then shiftDiv = If(freqReg(2) > 0, freqReg(2), 16)
                    Dim noiseHz As Double = TmsClockHz / shiftDiv
                    noisePhase += noiseHz / SampleRate
                    While noisePhase >= 1.0
                        noisePhase -= 1.0
                        Dim feedback As Integer = If((noiseControl And 4) <> 0,
                                                     ((lfsr And 1) Xor ((lfsr >> 1) And 1)),
                                                     (lfsr And 1))
                        lfsr = (lfsr >> 1) Or (feedback << 14)
                    End While
                    Dim noiseWave As Double = If((lfsr And 1) <> 0, 1.0, -1.0)
                    mix += noiseWave * VolumeTable(volReg(3))
                End If

                Dim scaled As Integer = CInt(mix * 7000.0)
                If scaled > 32767 Then scaled = 32767
                If scaled < -32768 Then scaled = -32768
                pcmSamples.Add(CShort(scaled))
            Next
        End While

        ' Wrap PCM samples in a standard 44-byte RIFF WAV header
        Dim byteLen As Integer = pcmSamples.Count * 2
        Dim ms As New MemoryStream(44 + byteLen)
        Dim bw As New BinaryWriter(ms)

        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"))
        bw.Write(36 + byteLen)
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"))
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "))
        bw.Write(16)
        bw.Write(CShort(1))              ' PCM
        bw.Write(CShort(1))              ' Mono
        bw.Write(SampleRate)
        bw.Write(SampleRate * 2)         ' ByteRate
        bw.Write(CShort(2))              ' BlockAlign
        bw.Write(CShort(16))             ' BitsPerSample
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"))
        bw.Write(byteLen)

        For Each smp As Short In pcmSamples
            bw.Write(smp)
        Next

        bw.Flush()
        ms.Position = 0
        Return ms
    End Function

End Module
