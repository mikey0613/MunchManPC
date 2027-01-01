Imports System.Windows.Forms

Public Module TitleAnimator

    Private Enum TitlePhase
        InitialHold = 0
        MonsterMarch = 1
        CircleChainLoop = 2
        PostLinkPause = 3
        Done = 4
        CheatMenu = 5
        CheatReadyToLaunch = 6
    End Enum

    Private Enum CheatStep
        WaitRound = 0
        WaitScreenTens = 1
        WaitScreenOnes = 2
        WaitLives = 3
    End Enum

    Private Phase As TitlePhase = TitlePhase.InitialHold
    Private HoldTimer As Integer = 0
    Private FrameCounter As Integer = 0
    Private RomWaitMn As Integer = &H200
    Private StepIndex As Integer = 0
    Private LaunchAsDemo As Boolean = False

    ' Secret "*#*" / "***" trigger & Cheat Menu selections
    Private SecretSeqStep As Integer = 0
    Private CurrentCheatStep As CheatStep = CheatStep.WaitRound
    Public CheatRound As Integer = 0       ' 0..2
    Public CheatScreen As Integer = 0      ' 0..19
    Public CheatLivesCount As Integer = 3  ' 1..9 (total Munch-Men)

    ' Exact GOLINK clockwise Dark Blue chain perimeter (Pages 34-35)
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

    Public ReadOnly Property ReadyToLaunchCheatGame As Boolean
        Get
            Return Phase = TitlePhase.CheatReadyToLaunch
        End Get
    End Property

    Public Sub StartTitleAnimation()
        Phase = TitlePhase.InitialHold
        HoldTimer = 120
        FrameCounter = 0
        RomWaitMn = &H200
        StepIndex = 0
        LaunchAsDemo = False
        SecretSeqStep = 0
        LoopIdx = 0
        EndPause = 0

        StopSound()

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
    ''' Supports both "*#*" (authentic TI-99/4A) and "***" to open the QA Cheat Menu.
    ''' </summary>
    Public Sub HandleTitleKeyInput(e As KeyEventArgs)
        ' Ignore standalone modifier keys so Shift+8 ("*") and Shift+3 ("#") register cleanly
        If e.KeyCode = Keys.ShiftKey OrElse e.KeyCode = Keys.ControlKey OrElse e.KeyCode = Keys.Menu Then
            Return
        End If

        If Phase = TitlePhase.CheatMenu Then
            HandleCheatMenuKey(e)
            Return
        End If

        Dim isStar As Boolean = (e.KeyCode = Keys.Multiply) OrElse (e.Shift AndAlso e.KeyCode = Keys.D8)
        Dim isHash As Boolean = (e.Shift AndAlso e.KeyCode = Keys.D3)

        If Phase = TitlePhase.InitialHold OrElse Phase = TitlePhase.MonsterMarch Then
            If isStar OrElse (SecretSeqStep = 1 AndAlso isHash) Then
                SecretSeqStep += 1
                If SecretSeqStep >= 3 Then
                    OpenCheatMenu()
                End If
                Return
            End If

            ' Any normal key starts the game via the Dark Blue chain loop
            SecretSeqStep = 0
            LaunchAsDemo = False
            Phase = TitlePhase.CircleChainLoop
            LoopIdx = 0
            EndPause = 0
            StopSound()
        ElseIf (Phase = TitlePhase.CircleChainLoop OrElse Phase = TitlePhase.PostLinkPause) AndAlso LaunchAsDemo Then
            LaunchAsDemo = False
        End If
    End Sub

    Private Sub OpenCheatMenu()
        Phase = TitlePhase.CheatMenu
        CurrentCheatStep = CheatStep.WaitRound
        CheatRound = 0
        CheatScreen = 0
        CheatLivesCount = 3

        StopSound()

        ' Clear screen to White (>20) and restore Black-on-White text colors (Pages 20-21)
        VdpReg7 = &HFF
        VdpFill(0, &H20, 768)
        VdpFill(&H386, &H1F, 6)
        VdpWriteByte(&H300, &HD0)

        ' Restore "(", ")", "-" glyphs in >5D, >5E, >5F so "(0-2)", "(00-19)", "(1-9)" render properly
        Array.Copy(Vram, &H940, Vram, &HAE8, 8)
        Array.Copy(Vram, &H948, Vram, &HAF0, 8)
        Array.Copy(Vram, &H968, Vram, &HAF8, 8)

        ' Display first prompt: "RND(0-2)" at VDP 165 (Row 5, Col 5)
        WriteCheatPrompt(165, "RND(0-2)")
    End Sub

    Private Sub HandleCheatMenuKey(e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then
            StartTitleAnimation()
            Return
        End If

        Dim digit As Integer = GetDigitFromKey(e.KeyCode)
        If digit < 0 Then Return

        Select Case CurrentCheatStep
            Case CheatStep.WaitRound
                If digit >= 0 AndAlso digit <= 2 Then
                    CheatRound = digit
                    VdpWriteByte(165 + 10, CByte(AscW("0"c) + digit))
                    CurrentCheatStep = CheatStep.WaitScreenTens
                    WriteCheatPrompt(229, "SCN(00-19)")
                End If

            Case CheatStep.WaitScreenTens
                If digit >= 0 AndAlso digit <= 1 Then
                    CheatScreen = digit * 10
                    VdpWriteByte(229 + 12, CByte(AscW("0"c) + digit))
                    CurrentCheatStep = CheatStep.WaitScreenOnes
                End If

            Case CheatStep.WaitScreenOnes
                If digit >= 0 AndAlso digit <= 9 Then
                    CheatScreen += digit
                    VdpWriteByte(229 + 13, CByte(AscW("0"c) + digit))
                    CurrentCheatStep = CheatStep.WaitLives
                    WriteCheatPrompt(293, "MM(1-9)")
                End If

            Case CheatStep.WaitLives
                If digit >= 1 AndAlso digit <= 9 Then
                    CheatLivesCount = digit
                    VdpWriteByte(293 + 9, CByte(AscW("0"c) + digit))
                    Phase = TitlePhase.CheatReadyToLaunch
                End If
        End Select
    End Sub

    Private Function GetDigitFromKey(k As Keys) As Integer
        If k >= Keys.D0 AndAlso k <= Keys.D9 Then Return CInt(k - Keys.D0)
        If k >= Keys.NumPad0 AndAlso k <= Keys.NumPad9 Then Return CInt(k - Keys.NumPad0)
        Return -1
    End Function

    Private Sub WriteCheatPrompt(vdpAddr As Integer, text As String)
        For i As Integer = 0 To text.Length - 1
            Dim ch As Char = text(i)
            Dim code As Byte
            If ch = "("c Then : code = &H5D
            ElseIf ch = ")"c Then : code = &H5E
            ElseIf ch = "-"c Then : code = &H5F
            Else : code = CByte(AscW(ch))
            End If
            VdpWriteByte(vdpAddr + i, code)
        Next
    End Sub

    Public Sub UpdateTitleTick()
        Select Case Phase
            Case TitlePhase.InitialHold
                HoldTimer -= 1
                If HoldTimer <= 0 Then
                    Phase = TitlePhase.MonsterMarch
                    PlaySoundList(SNDMV, loopSound:=True, maxTicks:=1800)
                End If

            Case TitlePhase.MonsterMarch
                Dim tickDelay As Integer = Math.Max(1, RomWaitMn \ 36)

                FrameCounter += 1
                If FrameCounter >= tickDelay Then
                    FrameCounter = 0
                    StepIndex += 1
                    ApplyLetterFrames(StepIndex)

                    If (StepIndex Mod 8) = 0 Then
                        If RomWaitMn > &H60 Then
                            RomWaitMn -= &H10
                        Else
                            RomWaitMn -= 1
                        End If

                        If RomWaitMn <= 0 Then
                            LaunchAsDemo = True
                            Phase = TitlePhase.CircleChainLoop
                            LoopIdx = 0
                            EndPause = 0
                            StopSound()
                        End If
                    End If
                End If
            Case TitlePhase.CircleChainLoop
                If LoopIdx < LoopCols.Length Then
                    Dim col As Integer = LoopCols(LoopIdx)
                    Dim row As Integer = LoopRows(LoopIdx)
                    VdpWriteByte(row * 32 + col, LoopTiles(LoopIdx))
                    LoopIdx += 1
                Else
                    Phase = TitlePhase.PostLinkPause
                    EndPause = 0
                End If
            Case TitlePhase.PostLinkPause
                EndPause += 1
                If EndPause >= 64 Then
                    Phase = TitlePhase.Done
                End If
            Case TitlePhase.Done, TitlePhase.CheatMenu, TitlePhase.CheatReadyToLaunch
                ' Handled by GameForm
        End Select
    End Sub
    Private Sub ApplyLetterFrames(stepNum As Integer)
        Dim patBuf(7) As Byte
        Dim munchFrame As Integer = stepNum Mod 3
        Array.Copy(DPC2RT, munchFrame * 8, patBuf, 0, 8)
        VdpWrite(&HB80, patBuf, 8)
        Dim monFrame As Integer = stepNum Mod 8
        Dim vdpAddrs As Integer() = {&HB00, &HC00, &HD00, &HF40, &HF80, &HFC0}
        For i As Integer = 0 To 5
            Array.Copy(DMON_ALL, (i * 64) + (monFrame * 8), patBuf, 0, 8)
            VdpWrite(vdpAddrs(i), patBuf, 8)
        Next
    End Sub

End Module