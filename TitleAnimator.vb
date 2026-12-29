Public Module TitleAnimator

    Private Enum TitlePhase
        IdleMarch = 0
        CircleChainLoop = 1
        Done = 2
    End Enum

    Private Phase As TitlePhase = TitlePhase.IdleMarch
    Private FrameCounter As Integer = 0
    Private StepDelay As Integer = 14
    Private StepIndex As Integer = 0
    Private LaunchAsDemo As Boolean = False

    ' Clockwise Dark Blue chain perimeter surrounding "PRESS ANY KEY TO BEGIN" (0:26 - 0:28)
    ' Top: Row 17, Cols 4..27 | Right: Col 27, Rows 18..19 | Bottom: Row 19, Cols 26..4 | Left: Col 4, Row 18
    Private ReadOnly LoopCols As Integer() = {
        4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27,
        27, 27,
        26, 25, 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4,
        4
    }
    Private ReadOnly LoopRows As Integer() = {
        17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17,
        18, 19,
        19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19,
        18
    }
    Private ReadOnly LoopTiles As Byte() = {
        &HC5, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC6,
        &HCC, &HCA,
        &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC3, &HC9,
        &HCC
    }
    Private LoopIdx As Integer = 0
    Private EndPause As Integer = 0

    Public ReadOnly Property ReadyForDemoMode As Boolean
        Get
            Return Phase = TitlePhase.Done AndAlso LaunchAsDemo
        End Get
    End Property

    Public ReadOnly Property ReadyToStartGame As Boolean
        Get
            Return Phase = TitlePhase.Done AndAlso Not LaunchAsDemo
        End Get
    End Property

    Public Sub StartTitleAnimation()
        Phase = TitlePhase.IdleMarch
        FrameCounter = 0
        StepDelay = 14
        StepIndex = 0
        LaunchAsDemo = False
        LoopIdx = 0
        EndPause = 0

        ' 1. White backdrop (>FF) with Light Green beveled border (>B0..>B7)
        VdpReg7 = &HFF
        VdpWriteByte(&H384, &H1F) ' Space (>20) = Black on White
        VdpFill(&H386, &H13, 6)   ' Text & digits (>30..>5F) = Black on steady Light Green bar

        ' 2. Monster letter colors for "M U N C H   M A N"
        VdpWriteByte(&H38E, &H3F) ' >70 (M): Light Green Munch-Man
        VdpWriteByte(&H38C, &HAF) ' >60 (U): Dark Yellow Monster A
        VdpWriteByte(&H390, &H1F) ' >80 (N): Black Monster B
        VdpWriteByte(&H394, &H8F) ' >A0 (C): Medium Red Monster C
        VdpWriteByte(&H39D, &HDF) ' >E8 (H): Magenta Monster D
        VdpWriteByte(&H39E, &H4F) ' >F0 (A): Dark Blue Monster E
        VdpWriteByte(&H39F, &H1F) ' >F8 (N): Black Monster F

        ' 3. Chain links (>C0..>CF) = Dark Blue on White (&H4F) for Title Screen
        VdpWriteByte(&H398, &H4F)
        VdpWriteByte(&H399, &H4F)
        VdpWriteByte(&H396, &H3F)
        VdpWriteByte(&H397, &H3F)

        ' 4. Blank out >5D, >5E, >5F so text bars are solid green across spaces
        VdpFill(&HAE8, 0, 24)

        ' 5. Draw initial frame and Title Screen map (no sprites on Title Screen)
        ApplyLetterFrames(0)
        VdpWrite(0, TITLES, 768)
        VdpWriteByte(&H300, &HD0)
    End Sub

    ''' <summary>
    ''' Call from GameForm.OnKeyDown when a key is pressed on the Title Screen.
    ''' </summary>
    Public Sub TriggerTitleKeyPress()
        If Phase = TitlePhase.IdleMarch Then
            LaunchAsDemo = False
            Phase = TitlePhase.CircleChainLoop
            LoopIdx = 0
            EndPause = 0
            PlaySoundList(SNDTI)
        ElseIf Phase = TitlePhase.CircleChainLoop AndAlso LaunchAsDemo Then
            ' If the player presses a key while the Demo chain loop is already drawing, switch to player mode!
            LaunchAsDemo = False
            PlaySoundList(SNDTI)
        End If
    End Sub

    Public Sub UpdateTitleTick()
        Select Case Phase
            Case TitlePhase.IdleMarch
                FrameCounter += 1
                If FrameCounter >= StepDelay Then
                    FrameCounter = 0
                    StepIndex += 1
                    ApplyLetterFrames(StepIndex)

                    ' Gradually accelerate every 10 steps down to top speed (StepDelay = 2)
                    If (StepIndex Mod 10) = 0 AndAlso StepDelay > 2 Then
                        StepDelay -= 1
                    End If

                    ' After ~22 seconds (~220 steps), draw the blue chain loop and enter Demo Mode!
                    If StepIndex >= 220 Then
                        LaunchAsDemo = True
                        Phase = TitlePhase.CircleChainLoop
                        LoopIdx = 0
                        EndPause = 0
                    End If
                End If

            Case TitlePhase.CircleChainLoop
                ' Draw 1 Dark Blue chain link per tick clockwise around "PRESS ANY KEY TO BEGIN"
                If LoopIdx < LoopCols.Length Then
                    Dim col As Integer = LoopCols(LoopIdx)
                    Dim row As Integer = LoopRows(LoopIdx)
                    VdpWriteByte(row * 32 + col, LoopTiles(LoopIdx))
                    LoopIdx += 1
                Else
                    EndPause += 1
                    If EndPause >= 25 Then
                        Phase = TitlePhase.Done
                    End If
                End If

            Case TitlePhase.Done
                ' GameForm launches StartNewGame(demoMode:=LaunchAsDemo)
        End Select
    End Sub

    Private Sub ApplyLetterFrames(stepNum As Integer)
        Dim patBuf(7) As Byte

        ' Both M's: 0 -> 1 -> 2 -> 2 chomp cycle
        Dim munchSeq As Integer() = {0, 1, 2, 2}
        Dim munchFrame As Integer = munchSeq(stepNum Mod 4)
        Array.Copy(DPC2RT, munchFrame * 8, patBuf, 0, 8)
        VdpWrite(&HB80, patBuf, 8)

        ' Hoonos letters (U, N, C, H, A, N): cycle through all 4 animation frames (0..3)
        Dim monFrame As Integer = stepNum Mod 8
        Dim vdpAddrs As Integer() = {&HB00, &HC00, &HD00, &HF40, &HF80, &HFC0}
        For i As Integer = 0 To 5
            Array.Copy(DMON_ALL, (i * 64) + (monFrame * 8), patBuf, 0, 8)
            VdpWrite(vdpAddrs(i), patBuf, 8)
        Next
    End Sub

End Module
