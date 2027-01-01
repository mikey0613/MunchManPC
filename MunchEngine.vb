Public Module MunchEngine

    Public Enum GameState
        ReadyIntro = 0
        Playing = 1
        CaughtMeltdown = 2
        LevelComplete = 3
        GameOver = 4
    End Enum

    Public Enum Direction
        None = 0
        Up = 1
        Down = 2
        Left = 3
        Right = 4
    End Enum

    Private Structure MonsterState
        Public X As Integer
        Public Y As Integer
        Public HomeX As Integer
        Public HomeY As Integer
        Public Dir As Direction
        Public BaseColor As Byte
        Public PenTimer As Integer
        Public InPen As Boolean
        Public ExitingPen As Boolean
    End Structure

    ' Core Game State
    Public CurrentState As GameState = GameState.ReadyIntro
    Private StateTimer As Integer = 0
    Private AnimTick As Integer = 0
    Public IsDemoMode As Boolean = False
    Public IsTestScoreMode As Boolean = False
    Private MazeBlackIntroTicks As Integer = 0
    Private PenWasScored(4) As Boolean

    ' Score & Progression
    Public Score As Integer = 0
    Public HighScore As Integer = 0
    Public ScreenLevel As Integer = 1
    Public Lives As Integer = 2
    Private LevelWallColor As Byte = &H4F
    Private LevelChainColor As Byte = &H8F

    ' Exact 1982 ROM Sub-Pixel Accumulators & Stall Values (TABLE8/TABLE9/TABLEA, Pages 6-7, 31, 45)
    Private LevelWaitPcNormal As Integer = 330
    Private LevelWaitPcEnergized As Integer = 218 ' WAITPC - >0070 (112) per MOVMAN Page 45
    Private LevelWaitMn As Integer = 345
    Private PlayerStepAccum As Integer = 0
    Private MonsterStepAccum As Integer = 0
    Private EnergizerWarnTicks As Integer = 90    ' Proportional to FLHCNT = >01F4 (500)
    Private EnergizerRedTicks As Integer = 18     ' Proportional to final >0064 (100) counts
    Private HitFreezeTimer As Integer = 0

    ' Player (Munch Man) State — mirrors SAVINC (0=Up, 1=Down, 2=Left, 3=Right) & KEY input (Pages 47-49)
    Private PlayerX As Integer = 128
    Private PlayerY As Integer = 96
    Private SavInc As Direction = Direction.Right      ' SAVINC: last active travel & facing direction
    Private DesiredDir As Direction = Direction.None ' Current directional input from keyboard/demo
    Private HasStartedMoving As Boolean = False
    Private PlayerIsMoving As Boolean = False
    Private LastChainCol As Integer = -1
    Private LastChainRow As Integer = -1

    ' Energizer & Monsters
    Private EnergizerTimer As Integer = 0
    Private LevelEnergizerTicks As Integer = 420
    Private LevelHoonosStepDelay As Integer = 2
    Private GhostsEatenCombo As Integer = 0
    Private Monsters(3) As MonsterState
    Private Rng As New Random()
    Private Rand16 As UShort = &H1234

    ' Corridor Navigation Grid (Bitmask per 32x24 cell: 8=Up, 4=Down, 2=Left, 1=Right, 0=Wall)
    Private ExitMask(31, 23) As Byte
    Private TotalChainTargets As Integer = 0
    Private ChainsLaidCount As Integer = 0
    Private ChainLinks(31, 23) As Byte
    Private FinalChainMask(31, 23) As Byte

    Public IsPaused As Boolean = False

    Public Sub TogglePause()
        If CurrentState = GameState.GameOver Then Return
        IsPaused = Not IsPaused

        If IsPaused Then
            WriteCenteredText(23, "    PAUSED    ")
        Else                      
            'Restore bottom row (either "ARE YOU READY?" or solid blue bottom border)
            If CurrentState = GameState.ReadyIntro Then
                WriteCenteredText(23, "ARE YOU READY?")
            Else
                For c As Integer = 9 To 22 : VdpWriteByte(23 * 32 + c, &H7) : Next
            End If
        End If
    End Sub

    ' =========================================================================
    ' INITIALIZE NEW GAME OR LEVEL
    ' =========================================================================
    Public Sub StartNewGame(Optional demoMode As Boolean = False)
        IsDemoMode = demoMode
        Score = 0
        ScreenLevel = 1
        Lives = 2

        ' Seed 16-bit TI-99/4A LFSR for Demo Mode (XML01, Page 29)
        If IsDemoMode Then
            Rand16 = CUShort(Environment.TickCount And &HFFFF)
            If Rand16 = 0 Then Rand16 = &H5A3C
        Else
            Rand16 = 0
        End If

        StartLevel(ScreenLevel)
    End Sub

    Public Sub StartCheatGame(roundNum As Integer, screenZeroBased As Integer, totalLives As Integer)
        IsDemoMode = False
        IsTestScoreMode = True
        Score = 0
        ScreenLevel = (roundNum * 20) + screenZeroBased + 1
        Lives = Math.Max(0, totalLives - 1)
        StartLevel(ScreenLevel)
    End Sub

    Private Function NextTiRandom() As UShort
        ' Exact 1:1 port of RANDNO (Page 50): RAND16 = (RAND16 * 28645 + 31417) Mod 65536
        Dim prod As UInteger = (CUInt(Rand16) * 28645UI + 31417UI) And &HFFFFUI
        Rand16 = CUShort(prod)
        Return Rand16
    End Function

    Private Sub ChooseDemoAutopilotDirection()
        ' Exact 1:1 port of NOKEYS (Page 47):
        ' Alternates perpendicular axis probes (Vertical -> Horizontal, Horizontal -> Vertical)
        Dim r As UShort = NextTiRandom()
        Dim temr14 As Integer = (CInt(r) >> 4) And &H3F ' ANDI TEMR14, >03F0 / SRL TEMR14, 4 (0..63)

        Dim isVertical As Boolean = (SavInc = Direction.Up OrElse SavInc = Direction.Down)

        If isVertical Then
            ' GOLR (Page 47): Currently moving Up or Down -> probe Left or Right
            If temr14 < 30 Then
                DesiredDir = Direction.Left
            Else
                DesiredDir = Direction.Right
            End If
        Else
            ' Currently moving Left or Right -> probe Up or Down
            If temr14 <= 25 Then
                DesiredDir = Direction.Down
            Else
                DesiredDir = Direction.Up
            End If
        End If

        ' Extra RANDNO call at FORCEM (Page 47) to preserve exact PRNG sequence
        NextTiRandom()
    End Sub

    Private Sub ApplyLevelThemeColors()
        ' Levels 1-3: Dark Blue walls (&H4F) + Red chains (&H8F)
        ' Levels 4-7: Light Green walls (&H3F) + Dark Blue chains (&H4F)
        ' Levels 8+:  Grey walls (&HEF) + Red chains (&H8F)
        If ScreenLevel <= 3 Then
            LevelWallColor = &H4F
            LevelChainColor = &H8F
        ElseIf ScreenLevel <= 7 Then
            LevelWallColor = &H3F
            LevelChainColor = &H4F
        Else
            Dim cycle As Integer = ((ScreenLevel - 8) \ 4) Mod 3
            If cycle = 0 Then
                LevelWallColor = &HEF ' Grey walls
                LevelChainColor = &H8F ' Red chains
            ElseIf cycle = 1 Then
                LevelWallColor = &H4F
                LevelChainColor = &H8F
            Else
                LevelWallColor = &H3F
                LevelChainColor = &H4F
            End If
        End If

        VdpFill(&H380, LevelWallColor, 6)   ' Walls (>00..>2F, including MUNCH/MAN pillars)
        VdpFill(&H386, &H1F, 6)             ' Black HUD & messages on white (>30..>5F)
        VdpWriteByte(&H38D, &H3F)           ' Corner energizers (>6C) start Light Green
        VdpFill(&H396, LevelWallColor, 4)   ' Pen box walls (>B0..>CF)
        VdpWriteByte(&H398, LevelChainColor) ' Chain links (>C0..>C7)
        VdpWriteByte(&H399, LevelChainColor) ' Chain links (>C8..>CF)
        VdpFill(&H39C, LevelWallColor, 2)   ' Pen score digits (>E0..>EF) match wall color
    End Sub

    Private Sub RestoreOpenPenDoors()
        ' Open all 4 outer pen doorways (>20) at runtime AFTER BuildNavigationGrid() has locked ExitMask
        VdpWrite(10 * 32 + 9, New Byte() {&H0, &H20, &H20}, 3)  ' Top-Left pen (door at Col 11)
        VdpWrite(14 * 32 + 9, New Byte() {&H0, &H20, &H20}, 3)  ' Bottom-Left pen (door at Col 11)
        VdpWrite(10 * 32 + 20, New Byte() {&H20, &H20, &H1}, 3) ' Top-Right pen (door at Col 20)
        VdpWrite(14 * 32 + 20, New Byte() {&H20, &H20, &H1}, 3) ' Bottom-Right pen (door at Col 20)
    End Sub

    Public Sub StartLevel(levelNum As Integer)
        ScreenLevel = levelNum
        CurrentState = If(IsDemoMode, GameState.Playing, GameState.ReadyIntro)
        StateTimer = If(IsDemoMode, 0, 240)
        AnimTick = 0
        EnergizerTimer = 0
        HitFreezeTimer = 0
        GhostsEatenCombo = 0
        PlayerStepAccum = 0
        MonsterStepAccum = 0
        IsPaused = False

        ' Load exact 1982 ROM parameters from TABLE8 (Round 1), TABLE9 (Round 2), TABLEA (Round 3+)
        Dim roundIdx As Integer = (ScreenLevel - 1) \ 20
        Dim screenIdx As Integer = (ScreenLevel - 1) Mod 20

        Dim rawEng As Integer
        If roundIdx = 0 Then
            rawEng = CInt(TABLE8(screenIdx, 0))
            LevelWaitPcNormal = CInt(TABLE8(screenIdx, 2))
            LevelWaitMn = CInt(TABLE8(screenIdx, 3))
        ElseIf roundIdx = 1 Then
            rawEng = CInt(TABLE9(screenIdx, 0))
            LevelWaitPcNormal = CInt(TABLE9(screenIdx, 1))
            LevelWaitMn = CInt(TABLE9(screenIdx, 2))
        Else
            rawEng = CInt(TABLEA(screenIdx, 0))
            LevelWaitPcNormal = CInt(TABLEA(screenIdx, 1))
            LevelWaitMn = CInt(TABLEA(screenIdx, 2))
        End If

        LevelWaitPcEnergized = Math.Max(100, LevelWaitPcNormal - &H70)
        LevelEnergizerTicks = Math.Max(180, (rawEng * 60) \ 333)
        EnergizerWarnTicks = Math.Max(60, (500 * 60) \ 333)
        EnergizerRedTicks = Math.Max(14, (100 * 60) \ 333)

        ' Set White backdrop & apply level-specific palette
        VdpReg7 = &HFF
        ApplyLevelThemeColors()

        ' 0:11 -> Start maze walls in Black (&H1F) momentarily before shifting to LevelWallColor (0:12)
        MazeBlackIntroTicks = 18
        VdpFill(&H380, &H1F, 6)
        VdpFill(&H396, &H1F, 2)

        ' Load Munch-Man and level monster patterns into Sprite Pattern Table (cycles DMONA..DMONT)
        VdpWrite(&H400, DPC2RT, 24)
        Dim monOffset As Integer = screenIdx * 64
        Dim monPat(63) As Byte
        Array.Copy(DMON_ALL, monOffset, monPat, 0, 64)
        VdpWrite(&H4C0, monPat, 64)

        ' Load level's Texas outline frame into Char >6C (&HB60)
        SetCornerTexasFrame()

        ' Write 704-byte Maze to VRAM Row 2 (address 64) and build navigation mask while pen walls are closed
        VdpWrite(64, SCREEN, 704)
        BuildNavigationGrid()

        ' Draw Top 2 HUD Rows & Reset Positions (opens pen doors in VRAM after BuildNavigationGrid)
        DrawHud()
        ResetActorPositions()
        UpdateSpriteTable()

        If IsDemoMode Then
            WriteCenteredText(23, "PRESS ANY KEY TO BEGIN")
            SetPillarLettersVisible(True)
            SetCornerTiFrame()
        Else
            PlaySoundList(SODCHM, loopSound:=False, maxTicks:=240)
        End If
    End Sub

    Private Sub SetCornerTexasFrame()
        ' Frames 0..2 = solid Texas (Levels 1..6), Frames 5..10 = hollow Texas (Levels 7+)
        Dim texasIdx As Integer
        If ScreenLevel <= 6 Then
            texasIdx = (ScreenLevel - 1) Mod 3
        Else
            texasIdx = 5 + ((ScreenLevel - 7) Mod 6)
        End If
        Dim buf(7) As Byte
        Array.Copy(DENG_ALL, texasIdx * 8, buf, 0, 8)
        VdpWrite(&HB60, buf, 8)
    End Sub

    Private Sub SetCornerTiFrame()
        ' Frame 3 = thin "TI" (Levels 1..3), Frame 4 = bold "TI" (Levels 4+)
        Dim tiIdx As Integer = If(ScreenLevel <= 3, 3, 4)
        Dim buf(7) As Byte
        Array.Copy(DENG_ALL, tiIdx * 8, buf, 0, 8)
        VdpWrite(&HB60, buf, 8)
    End Sub

    Private Sub ResetActorPositions()
        PlayerX = 128
        PlayerY = 96
        SavInc = Direction.Right
        DesiredDir = Direction.None
        HasStartedMoving = False
        PlayerIsMoving = False
        PlayerStepAccum = 0
        MonsterStepAccum = 0
        LastChainCol = -1
        LastChainRow = -1

        ' Reset pen score state and re-open all 4 outer pen doors for the new level or fresh life
        Array.Clear(PenWasScored, 0, PenWasScored.Length)
        RestoreOpenPenDoors()

        Monsters(0) = New MonsterState With {.X = 80, .Y = 80, .HomeX = 80, .HomeY = 80, .Dir = Direction.Left, .BaseColor = &H8, .PenTimer = 180, .InPen = True, .ExitingPen = False}
        Monsters(1) = New MonsterState With {.X = 80, .Y = 112, .HomeX = 80, .HomeY = 112, .Dir = Direction.Left, .BaseColor = &H4, .PenTimer = 180, .InPen = True, .ExitingPen = False}
        Monsters(2) = New MonsterState With {.X = 168, .Y = 80, .HomeX = 168, .HomeY = 80, .Dir = Direction.Right, .BaseColor = &HD, .PenTimer = 180, .InPen = True, .ExitingPen = False}
        Monsters(3) = New MonsterState With {.X = 168, .Y = 112, .HomeX = 168, .HomeY = 112, .Dir = Direction.Right, .BaseColor = &HA, .PenTimer = 180, .InPen = True, .ExitingPen = False}
    End Sub

    Private Sub SetPenDoorOpen(idx As Integer, isOpen As Boolean)
        Dim doorCols As Integer() = {11, 11, 20, 20}
        Dim doorRows As Integer() = {10, 14, 10, 14}
        Dim closedTiles As Byte() = {&H1, &H1, &H0, &H0}
        Dim addr As Integer = doorRows(idx) * 32 + doorCols(idx)
        VdpWriteByte(addr, If(isOpen, CByte(&H20), closedTiles(idx)))
    End Sub

    ' =========================================================================
    ' BUILD CORRIDOR WALKABILITY & EXIT BITMASKS FROM VRAM
    ' =========================================================================
    Private Function IsWalkableTile(tile As Byte) As Boolean
        ' Spaces (>20), energizers (>6C), chains (>C0..>CF), and corridor dots (>D0..>DF)
        If tile = &H20 OrElse tile = &H6C Then Return True
        If tile >= &HC0 AndAlso tile <= &HDF Then Return True
        Return False
    End Function

    Private Function IsWalkableCell(col As Integer, row As Integer) As Boolean
        If col < 0 OrElse col > 31 OrElse row < 2 OrElse row > 23 Then Return False
        Return IsWalkableTile(Vram(row * 32 + col))
    End Function

    Private Sub BuildNavigationGrid()
        Array.Clear(ExitMask, 0, ExitMask.Length)
        Array.Clear(ChainLinks, 0, ChainLinks.Length)
        Array.Clear(FinalChainMask, 0, FinalChainMask.Length)
        TotalChainTargets = 0
        ChainsLaidCount = 0

        ' 1. Build 4-way exit bitmasks (8=Up, 4=Down, 2=Left, 1=Right) for every walkable cell
        For r As Integer = 2 To 23
            For c As Integer = 0 To 31
                If Not IsWalkableCell(c, r) Then Continue For

                Dim mask As Byte = 0
                If IsWalkableCell(c, r - 1) Then mask = mask Or &H8 ' Up
                If IsWalkableCell(c, r + 1) Then mask = mask Or &H4 ' Down
                If c = 0 OrElse IsWalkableCell(c - 1, r) Then mask = mask Or &H2 ' Left (includes warp tunnel)
                If c = 31 OrElse IsWalkableCell(c + 1, r) Then mask = mask Or &H1 ' Right (includes warp tunnel)

                ' One-way lair: block entering Row 12 lair from Col 12 (Right) or Col 19 (Left)
                If r = 12 AndAlso c = 12 Then mask = mask And Not CByte(&H1)
                If r = 12 AndAlso c = 19 Then mask = mask And Not CByte(&H2)

                ExitMask(c, r) = mask
                FinalChainMask(c, r) = mask
            Next
        Next

        ' Force exact T-junction tiles beside the center lair: Left = >CE (&HE), Right = >CD (&HD)
        FinalChainMask(12, 12) = &HE
        FinalChainMask(19, 12) = &HD

        ' 2. Flood-fill from Munch Man's spawn (16, 12) to count ONLY reachable chainable tiles
        Dim visited(31, 23) As Boolean
        Dim q As New Queue(Of Point)()
        q.Enqueue(New Point(16, 12))
        visited(16, 12) = True

        While q.Count > 0
            Dim p As Point = q.Dequeue()
            Dim isCenterLair As Boolean = (p.Y = 12 AndAlso p.X >= 13 AndAlso p.X <= 18)
            If Not isCenterLair Then
                TotalChainTargets += 1
            End If

            Dim m As Byte = ExitMask(p.X, p.Y)
            If (m And &H8) <> 0 AndAlso Not visited(p.X, p.Y - 1) Then
                visited(p.X, p.Y - 1) = True
                q.Enqueue(New Point(p.X, p.Y - 1))
            End If
            If (m And &H4) <> 0 AndAlso Not visited(p.X, p.Y + 1) Then
                visited(p.X, p.Y + 1) = True
                q.Enqueue(New Point(p.X, p.Y + 1))
            End If
            Dim leftX As Integer = If(p.X = 0, 31, p.X - 1)
            If (m And &H2) <> 0 AndAlso Not visited(leftX, p.Y) Then
                visited(leftX, p.Y) = True
                q.Enqueue(New Point(leftX, p.Y))
            End If
            Dim rightX As Integer = If(p.X = 31, 0, p.X + 1)
            If (m And &H1) <> 0 AndAlso Not visited(rightX, p.Y) Then
                visited(rightX, p.Y) = True
                q.Enqueue(New Point(rightX, p.Y))
            End If
        End While
    End Sub

    ' =========================================================================
    ' 3. INPUT BUFFERING (Call from GameForm OnKeyDown / UpdateGameTick)
    ' =========================================================================
    Public Sub BufferDirectionInput(dir As Direction)
        If dir <> Direction.None Then
            DesiredDir = dir

            ' Pressing any directional key while "ARE YOU READY?" is displayed starts active play!
            If CurrentState = GameState.ReadyIntro AndAlso Not IsDemoMode Then
                BeginActivePlay()
            End If
        End If
    End Sub

    ' =========================================================================
    ' 4. MAIN 60 HZ GAMEPLAY TICK
    ' =========================================================================
    Public Sub UpdateGameplayTick()
        If IsPaused Then Return
        AnimTick += 1

        ' Momentary Black -> LevelWallColor transition on maze load-in (0:11 -> 0:12)
        If MazeBlackIntroTicks > 0 Then
            MazeBlackIntroTicks -= 1
            If MazeBlackIntroTicks = 0 Then
                VdpFill(&H380, LevelWallColor, 6)
                VdpFill(&H396, LevelWallColor, 2)
            End If
        End If

        Select Case CurrentState
            Case GameState.ReadyIntro
                ' Blink "MUNCH" & "MAN" pillars, "ARE YOU READY?", and corner Texas icons until a key is pressed
                If (AnimTick Mod 24) = 0 Then
                    Dim showBlink As Boolean = (((AnimTick \ 24) Mod 2) = 0)
                    SetPillarLettersVisible(showBlink)
                    WriteCenteredText(23, If(showBlink, "ARE YOU READY?", "              "))
                    VdpWriteByte(&H38D, If(showBlink, CByte(&H3F), CByte(&H8F)))
                End If

            Case GameState.Playing
                UpdatePlayingTick()

            Case GameState.CaughtMeltdown
                StateTimer -= 1
                Dim splatFrame As Integer = Math.Min(10, (90 - StateTimer) \ 8)
                VdpWriteByte(&H302, CByte(&HC0 + splatFrame))
                If StateTimer <= 0 Then
                    If Lives > 0 Then
                        Lives -= 1
                        DrawHud()
                        ResetActorPositions()
                        UpdateSpriteTable()

                        If IsDemoMode Then
                            CurrentState = GameState.Playing
                            WriteCenteredText(23, "PRESS ANY KEY TO BEGIN")
                        Else
                            ' Return Munch Man to the center lair and wait in "ARE YOU READY?" until a key is pressed
                            CurrentState = GameState.ReadyIntro
                            AnimTick = 0
                            SetPillarLettersVisible(True)
                            VdpWriteByte(&H38D, &H3F)
                            SetCornerTexasFrame()
                            WriteCenteredText(23, "ARE YOU READY?")
                            PlaySoundList(SODCHM, loopSound:=False, maxTicks:=144)
                        End If
                    Else
                        CurrentState = GameState.GameOver
                        StateTimer = 90
                        VdpWriteByte(&H300, &HD0)

                        For s As Integer = 1 To 4
                            DrawPenScore(s, False)
                        Next

                        Dim topStr As String = "GAME"
                        Dim botStr As String = "OVER"
                        For i As Integer = 0 To 3
                            VdpWriteByte(10 * 32 + 14 + i, CByte(AscW(topStr(i))))
                            VdpWriteByte(14 * 32 + 14 + i, CByte(AscW(botStr(i))))
                        Next
                        If Not IsDemoMode Then
                            WriteCenteredText(23, "  GAME  OVER  ")
                        End If
                    End If
                End If

            Case GameState.LevelComplete
                StateTimer -= 1
                Dim spinDirs As Direction() = {Direction.Right, Direction.Down, Direction.Left, Direction.Up}
                SavInc = spinDirs((AnimTick \ 6) Mod 4)

                Select Case SavInc
                    Case Direction.Left : VdpWrite(&H400, DPC2LT, 24)
                    Case Direction.Up : VdpWrite(&H400, DPC2UP, 24)
                    Case Direction.Down : VdpWrite(&H400, DPC2DN, 24)
                    Case Else : VdpWrite(&H400, DPC2RT, 24)
                End Select

                VdpWrite(&H300, New Byte() {CByte(PlayerY - 1), CByte(PlayerX), &H81, &H3}, 4)

                If StateTimer <= 0 Then
                    StartLevel(ScreenLevel + 1)
                End If

            Case GameState.GameOver
                If IsDemoMode Then
                    StateTimer -= 1
                    If StateTimer <= 0 Then
                        IsDemoMode = False
                    End If
                End If
        End Select
    End Sub

    Private Sub SetPillarLettersVisible(visible As Boolean)
        Dim munchTiles As Byte() = {&H2A, &H2B, &H2C, &H2D, &H2E} ' M U N C H at Col 6, Rows 10..14
        For i As Integer = 0 To 4
            VdpWriteByte((10 + i) * 32 + 6, If(visible, munchTiles(i), CByte(&H20)))
        Next

        Dim manTiles As Byte() = {&H2A, &H2F, &H29, &H28} ' M A N at Col 25, Rows 11..14
        For i As Integer = 0 To 3
            VdpWriteByte((11 + i) * 32 + 25, If(visible, manTiles(i), CByte(&H20)))
        Next
    End Sub

    Private Sub BeginActivePlay()
        CurrentState = GameState.Playing

        ' Ensure "MUNCH" & "MAN" pillars stay visible and energizers start Light Green
        SetPillarLettersVisible(True)
        VdpWriteByte(&H38D, &H3F)

        ' Replace "ARE YOU READY?" with solid bottom border
        For c As Integer = 9 To 22
            VdpWriteByte(23 * 32 + c, &H7)
        Next

        ' Start active play with the "TI" logo in all 4 corners
        SetCornerTiFrame()
    End Sub

    Private Sub ApplyLevelEnergizerFrame(phaseBit As Integer)
        ' DENG_ALL varies across levels (ScreenLevel 1..20)
        Dim engBuf(7) As Byte
        If phaseBit = 0 Then
            ' "TI" logo variant (subtle style variation on higher levels)
            If (ScreenLevel Mod 2) = 1 Then
                engBuf = HexToBytes("FC 30 30 30 07 02 02 07")
            Else
                engBuf = HexToBytes("7E 18 18 18 0E 04 04 0E")
            End If
        Else
            ' Texas state outline variant from DENG_ALL (offsets 8, 16, 24 cycle per level)
            Dim txOffset As Integer = 8 + (((ScreenLevel - 1) Mod 3) * 8)
            If txOffset + 8 > DENG_ALL.Length Then txOffset = 24
            Array.Copy(DENG_ALL, txOffset, engBuf, 0, 8)
        End If
        VdpWrite(&HB60, engBuf, 8)
    End Sub

    ' =========================================================================
    ' 5. ACTIVE GAMEPLAY FRAME STEP (Player, Chains, Energizers, Hoonos AI)
    ' =========================================================================
    Private Sub UpdatePlayingTick()
        ' Exact COINCIDENCE hit-stop delay (DELAYO >10 + DELAYA >05 = 21 ticks, Page 36)
        If HitFreezeTimer > 0 Then
            HitFreezeTimer -= 1
            UpdateSpriteTable()
            Return
        End If

        ' Toggle >6C (&HB60) between "TI" logo and Texas outline every 20 ticks during gameplay
        If (AnimTick Mod 20) = 0 Then
            If ((AnimTick \ 20) Mod 2) = 0 Then
                SetCornerTiFrame()
            Else
                SetCornerTexasFrame()
            End If
        End If

        ' Update Energizer countdown & proportional CHKCOL warning thresholds (Page 42)
        If EnergizerTimer > 0 Then
            EnergizerTimer -= 1

            If EnergizerTimer = EnergizerRedTicks Then
                ' Final >0064 (100) counts: maze walls, pen walls, and pen digits turn solid Red ONCE
                VdpFill(&H380, &H8F, 6)
                VdpFill(&H396, &H8F, 2)
                VdpWriteByte(&H39C, &H8F)
                VdpWriteByte(&H398, LevelChainColor)
                VdpWriteByte(&H399, LevelChainColor)
            ElseIf EnergizerTimer <= 0 Then
                ' Energizer expired: restore normal maze colors & clear all 4 pen score boxes
                VdpFill(&H380, LevelWallColor, 6)
                VdpFill(&H396, LevelWallColor, 2)
                VdpWriteByte(&H39C, LevelWallColor)
                VdpWriteByte(&H398, LevelChainColor)
                VdpWriteByte(&H399, LevelChainColor)
                VdpWriteByte(&H38D, &H3F)

                For s As Integer = 1 To 4
                    DrawPenScore(s, False)
                Next

                GhostsEatenCombo = 0
            End If
        End If

        ' Sub-pixel fractional speed accumulator anchored to Screen 1 normal Munch Man = 1.00 px/tick (330/WAITPC)
        Dim activeWaitPc As Integer = If(EnergizerTimer > 0, LevelWaitPcEnergized, LevelWaitPcNormal)
        PlayerStepAccum += (330 * 1000) \ activeWaitPc
        While PlayerStepAccum >= 1000
            PlayerStepAccum -= 1000
            StepPlayerMovement()
        End While

        ' Hoonos move at exact ROM speed (330/WAITMN) — ROM does NOT slow WAITMN during energizer!
        MonsterStepAccum += (330 * 1000) \ LevelWaitMn
        While MonsterStepAccum >= 1000
            MonsterStepAccum -= 1000
            For i As Integer = 0 To 3
                StepMonsterMovement(i)
            Next
        End While
        CheckCollisions()
        UpdateSpriteTable()
    End Sub

    Private Sub StepPlayerMovement()
        Dim alignedX As Boolean = ((PlayerX Mod 8) = 0)
        Dim alignedY As Boolean = ((PlayerY Mod 8) = 0)
        Dim col As Integer = (PlayerX \ 8) And 31
        Dim row As Integer = (PlayerY \ 8)

        ' In Demo Mode, run the exact TI-99/4A NOKEYS perpendicular-axis probe every movement tick
        If IsDemoMode Then
            ChooseDemoAutopilotDirection()
            HasStartedMoving = True
        End If

        If alignedX AndAlso alignedY Then
            Dim mask As Byte = ExitMask(col, row)

            If Not HasStartedMoving Then
                If DesiredDir = Direction.None Then
                    PlayerIsMoving = False
                    Return
                End If
                HasStartedMoving = True
            End If

            ' 1. UPKEY / DNKEY / LFKEY / RTKEY (Pages 47-48): test DesiredDir exit bit
            If DesiredDir <> Direction.None AndAlso CanMoveInDir(mask, DesiredDir) Then
                SavInc = DesiredDir
                PlayerIsMoving = True
                GoTo DoneCh
            End If

            ' 2. CHKSTP (Page 49): DesiredDir blocked -> test previous direction SAVINC
            If CanMoveInDir(mask, SavInc) Then
                PlayerIsMoving = True
                GoTo DoneCh
            End If

            ' 3. ENDCHK (Page 49): Both blocked -> stop in place while preserving SAVINC facing direction
            PlayerIsMoving = False
            Return
        Else
            ' Human player only: allow immediate 180-degree reversal mid-tile
            If Not IsDemoMode AndAlso IsOppositeDir(SavInc, DesiredDir) Then
                SavInc = DesiredDir
                PlayerIsMoving = True
            End If
        End If

DoneCh:
        Select Case SavInc
            Case Direction.Up : PlayerY -= 1
            Case Direction.Down : PlayerY += 1
            Case Direction.Left : PlayerX -= 1
            Case Direction.Right : PlayerX += 1
        End Select

        ' Horizontal wrap-around tunnel
        If PlayerX < 0 Then PlayerX = 248
        If PlayerX > 248 Then PlayerX = 0

        ' Check tile interactions on tile center
        If (PlayerX Mod 8) = 0 AndAlso (PlayerY Mod 8) = 0 Then
            Dim newCol As Integer = PlayerX \ 8
            Dim newRow As Integer = PlayerY \ 8
            HandleTileEntered(newCol, newRow)
        End If
    End Sub

    Private Sub HandleTileEntered(col As Integer, row As Integer)
        Dim addr As Integer = row * 32 + col
        Dim tile As Byte = Vram(addr)

        ' 1. Energizer ("TI" / Texas) pickup (>6C) -> plays SNDENG, turns Hoonos black & remaining TI logos Red
        If tile = &H6C Then
            VdpWriteByte(addr, &H20)
            AddScore(70)
            EnergizerTimer = LevelEnergizerTicks
            GhostsEatenCombo = 0

            VdpFill(&H380, LevelWallColor, 6)
            VdpFill(&H396, LevelWallColor, 2)
            VdpWriteByte(&H39C, LevelWallColor)
            VdpWriteByte(&H398, LevelChainColor)
            VdpWriteByte(&H399, LevelChainColor)
            VdpWriteByte(&H38D, &H8F)
            If Not IsDemoMode Then PlaySoundList(SNDENG)

            For i As Integer = 0 To 3
                If Not Monsters(i).InPen AndAlso Not Monsters(i).ExitingPen Then
                    Monsters(i).Dir = GetOppositeDir(Monsters(i).Dir)
                End If
            Next

            ' Stamp the chain link underneath the energizer without cutting off SNDENG
            LayChainAtTile(col, row, playDotSound:=False)
            Return
        End If

        ' 2. Stamp the final woven chain link on normal corridor tiles
        LayChainAtTile(col, row, playDotSound:=True)
    End Sub

    Private Sub LayChainAtTile(col As Integer, row As Integer, Optional playDotSound As Boolean = True)
        ' Never lay chain inside the center lair
        If row = 12 AndAlso col >= 13 AndAlso col <= 18 Then Return

        Dim addr As Integer = row * 32 + col
        Dim tile As Byte = Vram(addr)

        ' Only stamp when entering an unchained corridor tile
        If tile = &H20 OrElse (tile >= &HD0 AndAlso tile <= &HDF) Then
            If ChainLinks(col, row) <> 0 Then
                Return
            End If

            Dim shapeBits As Byte = FinalChainMask(col, row)
            If shapeBits = 0 Then
                Return
            End If

            ChainLinks(col, row) = shapeBits
            VdpWriteByte(addr, CByte(&HC0 Or shapeBits))

            ChainsLaidCount += 1
            AddScore(10)
            If playDotSound AndAlso Not IsDemoMode Then PlaySoundList(SNDMU)

            If ChainsLaidCount >= TotalChainTargets Then
                CurrentState = GameState.LevelComplete
                StateTimer = 150
                If Not IsDemoMode Then PlaySoundList(SNDWIN)
                ShowCenterLairIntermission()
            End If
        End If
    End Sub

    Private Sub ShowCenterLairIntermission()
        ' Authentic TI-99/4A center lair reward messages (0:50, 1:50, 3:29, 4:18)
        Dim topWords As String() = {"GOOD", "LINK", "GOOD", "NICE", "MOVE"}
        Dim botWords As String() = {"WORK", " IT ", "PLAY", "SHOW", "FAST"}
        Dim msgIdx As Integer = (ScreenLevel - 1) Mod topWords.Length
        Dim topStr As String = topWords(msgIdx)
        Dim botStr As String = botWords(msgIdx)
        For i As Integer = 0 To 3
            VdpWriteByte(10 * 32 + 14 + i, CByte(AscW(topStr(i))))
            VdpWriteByte(14 * 32 + 14 + i, CByte(AscW(botStr(i))))
        Next
    End Sub

    ' =========================================================================
    ' 6. HOONOS ENEMY MOVEMENT & CHASE/FLEE AI
    ' =========================================================================
    Private Sub StepMonsterMovement(idx As Integer)
        Dim m As MonsterState = Monsters(idx)

        ' 1. Waiting inside outer pen or center lair before release
        If m.InPen Then
            If m.PenTimer > 0 Then
                m.PenTimer -= 1
            End If

            ' Eaten Hoonos in the center lair (Y = 96) stay inside until the energizer finishes
            Dim canRelease As Boolean = (m.PenTimer <= 0) AndAlso (m.Y <> 96 OrElse EnergizerTimer <= 0)

            If canRelease Then
                m.InPen = False
                For s As Integer = 1 To 4
                    DrawPenScore(s, False)
                Next

                ' Outer pen doors stay open until a Hoonos is eaten; walk horizontally out to Col 12 or Col 19
                m.ExitingPen = True
                m.Dir = If(idx < 2, Direction.Right, Direction.Left)
            End If
            Monsters(idx) = m
            Return
        End If

        ' 2. Walking horizontally out of outer pen OR out of the sides of the center lair
        If m.ExitingPen Then
            If m.Y = 96 Then
                If idx < 2 Then
                    m.X -= 1
                    If m.X <= 96 Then
                        m.X = 96
                        m.ExitingPen = False
                        m.Dir = Direction.Up
                    End If
                Else
                    m.X += 1
                    If m.X >= 152 Then
                        m.X = 152
                        m.ExitingPen = False
                        m.Dir = Direction.Down
                    End If
                End If
            Else
                If idx < 2 Then
                    m.X += 1
                    If m.X >= 96 Then
                        m.X = 96
                        m.ExitingPen = False
                        m.Dir = If(idx = 0, Direction.Down, Direction.Up)
                    End If
                Else
                    m.X -= 1
                    If m.X <= 152 Then
                        m.X = 152
                        m.ExitingPen = False
                        m.Dir = If(idx = 2, Direction.Down, Direction.Up)
                    End If
                End If
            End If
            Monsters(idx) = m
            Return
        End If
        ' 3. Authentic 1982 TI-99/4A Intersection Decision (MOVMON / MDECID)
        If (m.X Mod 8) = 0 AndAlso (m.Y Mod 8) = 0 Then
            Dim col As Integer = (m.X \ 8) And 31
            Dim row As Integer = m.Y \ 8
            Dim mask As Byte = ExitMask(col, row)
            Dim opp As Direction = GetOppositeDir(m.Dir)
            Dim candidates As New List(Of Direction)(4)
            For Each d As Direction In New Direction() {Direction.Up, Direction.Left, Direction.Down, Direction.Right}
                If d <> opp AndAlso CanMoveInDir(mask, d) Then
                    candidates.Add(d)
                End If
            Next
            If candidates.Count = 0 Then
                If CanMoveInDir(mask, opp) Then m.Dir = opp
            ElseIf candidates.Count = 1 Then
                m.Dir = candidates(0)
            ElseIf EnergizerTimer > 0 Then
                m.Dir = candidates(Rng.Next(candidates.Count))
            Else
                Dim tx As Integer = PlayerX
                Dim ty As Integer = PlayerY
                Select Case idx
                    Case 0
                        tx = PlayerX
                        ty = PlayerY
                    Case 1
                        Select Case SavInc
                            Case Direction.Up : ty -= 32
                            Case Direction.Down : ty += 32
                            Case Direction.Left : tx -= 32
                            Case Direction.Right : tx += 32
                        End Select
                    Case 2
                        If Rng.Next(2) = 0 Then
                            m.Dir = candidates(Rng.Next(candidates.Count))
                            GoTo MoveMonsterStep
                        End If
                    Case 3
                        Dim distToPlayer As Integer = Math.Abs(m.X - PlayerX) + Math.Abs(m.Y - PlayerY)
                        If distToPlayer < 64 Then
                            tx = 200
                            ty = 152
                        End If
                End Select
                Dim bestDir As Direction = candidates(0)
                Dim bestManhattan As Integer = Integer.MaxValue
                For Each d As Direction In candidates
                    Dim nx As Integer = m.X + If(d = Direction.Left, -8, If(d = Direction.Right, 8, 0))
                    Dim ny As Integer = m.Y + If(d = Direction.Up, -8, If(d = Direction.Down, 8, 0))
                    Dim manhattan As Integer = Math.Abs(nx - tx) + Math.Abs(ny - ty)
                    If manhattan < bestManhattan Then
                        bestManhattan = manhattan
                        bestDir = d
                    End If
                Next
                m.Dir = bestDir
            End If
        End If
MoveMonsterStep:
        Select Case m.Dir
            Case Direction.Up : m.Y -= 1
            Case Direction.Down : m.Y += 1
            Case Direction.Left : m.X -= 1
            Case Direction.Right : m.X += 1
        End Select
        If m.X < 0 Then m.X = 248
        If m.X > 248 Then m.X = 0
        Monsters(idx) = m
    End Sub

    Private Sub DrawPenScore(comboStep As Integer, showScore As Boolean)
        ' Fixed pen order across:
        ' 1st (100) = Top-Left, 2nd (200) = Top-Right, 3rd (400) = Bottom-Left, 4th (800) = Bottom-Right
        If comboStep < 1 OrElse comboStep > 4 Then Return
        Dim penStartCols As Integer() = {9, 20, 9, 20}
        Dim penRows As Integer() = {10, 10, 14, 14}
        Dim slotIdx As Integer = comboStep - 1
        Dim baseAddr As Integer = penRows(slotIdx) * 32 + penStartCols(slotIdx)
        If Not showScore Then
            ' Once a pen has been scored, clearing its digits leaves that pen door CLOSED until death or new level!
            If PenWasScored(comboStep) Then
                VdpWrite(baseAddr, New Byte() {&H0, &H20, &H1}, 3)
            End If
        Else
            PenWasScored(comboStep) = True
            Dim leadTiles As Byte() = {&HE2, &HE3, &HE4, &HE5} ' 100, 200, 400, 800
            VdpWrite(baseAddr, New Byte() {leadTiles(slotIdx), &HE0, &HE1}, 3)
        End If
    End Sub
    ' =========================================================================
    ' 7. COLLISIONS, HUD & SPRITE ATTRIBUTE TABLE UPDATES
    ' =========================================================================
    Private Sub CheckCollisions()
        For i As Integer = 0 To 3
            If Monsters(i).InPen Then Continue For
            If Math.Abs(PlayerX - Monsters(i).X) <= 5 AndAlso Math.Abs(PlayerY - Monsters(i).Y) <= 5 Then
                If EnergizerTimer > 0 Then
                    GhostsEatenCombo += 1
                    Dim bonus As Integer = 100 * (1 << (GhostsEatenCombo - 1))
                    AddScore(bonus)
                    If Not IsDemoMode Then PlaySoundList(SODEAT)
                    DrawPenScore(GhostsEatenCombo, True)
                    Dim lairSlotsX As Integer() = {109, 119, 129, 139}
                    Monsters(i).X = lairSlotsX(i)
                    Monsters(i).Y = 96
                    Monsters(i).InPen = True
                    Monsters(i).ExitingPen = False
                    Monsters(i).PenTimer = 120
                    HitFreezeTimer = 21 ' Exact DELAYO (>10 = 16) + DELAYA (>05 = 5) ticks on Page 36
                    Exit For
                Else
                    CurrentState = GameState.CaughtMeltdown
                    StateTimer = 90
                    If Not IsDemoMode Then PlaySoundList(SNEND)
                    Exit For
                End If
            End If
        Next
    End Sub

    Private Sub UpdateSpriteTable()
        Select Case SavInc
            Case Direction.Left : VdpWrite(&H400, DPC2LT, 24)
            Case Direction.Up : VdpWrite(&H400, DPC2UP, 24)
            Case Direction.Down : VdpWrite(&H400, DPC2DN, 24)
            Case Else : VdpWrite(&H400, DPC2RT, 24)
        End Select
        Dim chompSeq As Integer() = {0, 1, 2, 2}
        Dim mouthFrame As Integer = If(Not PlayerIsMoving, 0, chompSeq((AnimTick \ 3) Mod 4))
        VdpWrite(&H300, New Byte() {CByte(PlayerY - 1), CByte(PlayerX), CByte(&H80 + mouthFrame), &H3}, 4)
        Dim monFrame As Byte = CByte(&H98 + ((AnimTick \ 4) And 7))
        For i As Integer = 0 To 3
            Dim col As Byte = Monsters(i).BaseColor
            If EnergizerTimer > 0 Then
                If EnergizerTimer <= EnergizerWarnTicks Then
                    ' Toggle Black <-> Original Color across FLHCNT (>01F4 = 500 -> ~9 ticks per half-cycle)
                    Dim showOriginal As Boolean = (((EnergizerTimer \ 9) Mod 2) = 0)
                    col = If(showOriginal, Monsters(i).BaseColor, CByte(&H1))
                Else
                    col = &H1
                End If
            End If
            VdpWrite(&H304 + i * 4, New Byte() {CByte(Monsters(i).Y - 1), CByte(Monsters(i).X), monFrame, col}, 4)
        Next
        VdpWriteByte(&H314, &HD0)
    End Sub
    Private Sub AddScore(points As Integer)
        Score += points
        If Score > HighScore Then HighScore = Score
        DrawHud()
    End Sub

    Private Sub DrawHud()
        VdpFill(0, &H20, 64)
        Dim labelText As String = If(IsDemoMode, "DEMO SCORE", If(IsTestScoreMode, "TEST SCORE", "YOUR SCORE"))
        Dim displayScreen As Integer = ((ScreenLevel - 1) Mod 20) + 1
        Dim row0 As String = String.Format("   HIGH SCORE <{0:D6}>", HighScore)
        Dim row1 As String = String.Format("{0:D2} {1} <{2:D6}>", displayScreen, labelText, Score)
        For i As Integer = 0 To row0.Length - 1
            VdpWriteByte(i, CByte(AscW(row0(i))))
        Next
        For i As Integer = 0 To row1.Length - 1
            VdpWriteByte(32 + i, CByte(AscW(row1(i))))
        Next
        ' Draw reserve Munch-Man life icons (>74) at top right (Row 1, Cols 24..)
        For l As Integer = 0 To Math.Min(Lives, 5) - 1
            VdpWriteByte(32 + 24 + l, &H74)
        Next
    End Sub

    Private Sub ChooseDemoAutopilotDirection(col As Integer, row As Integer, mask As Byte)
        Dim opp As Direction = GetOppositeDir(SavInc)
        Dim validDirs As New List(Of Direction)(4)
        For Each d As Direction In New Direction() {Direction.Up, Direction.Left, Direction.Down, Direction.Right}
            If CanMoveInDir(mask, d) Then validDirs.Add(d)
        Next
        If validDirs.Count = 0 Then Return

        Dim bestDir As Direction = validDirs(0)
        Dim bestScore As Integer = Integer.MinValue

        For Each d As Direction In validDirs
            Dim nc As Integer = (col + If(d = Direction.Left, -1, If(d = Direction.Right, 1, 0)) + 32) Mod 32
            Dim nr As Integer = row + If(d = Direction.Up, -1, If(d = Direction.Down, 1, 0))
            Dim nx As Integer = nc * 8
            Dim ny As Integer = nr * 8

            Dim evalScore As Integer = Rng.Next(0, 25)
            If d = opp AndAlso validDirs.Count > 1 Then evalScore -= 60 ' Avoid jittery backtracking

            ' Prefer unchained corridor tiles and corner energizers
            Dim nextTile As Byte = Vram(nr * 32 + nc)
            If nextTile = &H6C Then
                evalScore += 180
            ElseIf nextTile = &H20 OrElse (nextTile >= &HD0 AndAlso nextTile <= &HDF) Then
                evalScore += 90
            End If

            ' Evaluate Hoonos proximity (chase if energized, evade if dangerous)
            For i As Integer = 0 To 3
                If Monsters(i).InPen Then Continue For
                Dim dist As Integer = Math.Abs(nx - Monsters(i).X) + Math.Abs(ny - Monsters(i).Y)
                If EnergizerTimer > 0 Then
                    evalScore += Math.Max(0, 120 - dist)
                ElseIf dist < 40 Then
                    evalScore -= (50 - dist) * 10
                End If
            Next

            If evalScore > bestScore Then
                bestScore = evalScore
                bestDir = d
            End If
        Next

        DesiredDir = bestDir
    End Sub

    Private Sub WriteCenteredText(row As Integer, text As String)
        Dim startCol As Integer = (32 - text.Length) \ 2
        For i As Integer = 0 To text.Length - 1
            VdpWriteByte(row * 32 + startCol + i, CByte(AscW(text(i))))
        Next
    End Sub

    Private Function CanMoveInDir(mask As Byte, dir As Direction) As Boolean
        Select Case dir
            Case Direction.Up : Return (mask And &H8) <> 0
            Case Direction.Down : Return (mask And &H4) <> 0
            Case Direction.Left : Return (mask And &H2) <> 0
            Case Direction.Right : Return (mask And &H1) <> 0
            Case Else : Return False
        End Select
    End Function

    Private Function GetOppositeDir(dir As Direction) As Direction
        Select Case dir
            Case Direction.Up : Return Direction.Down
            Case Direction.Down : Return Direction.Up
            Case Direction.Left : Return Direction.Right
            Case Direction.Right : Return Direction.Left
            Case Else : Return Direction.None
        End Select
    End Function

    Private Function IsOppositeDir(d1 As Direction, d2 As Direction) As Boolean
        Return d1 <> Direction.None AndAlso GetOppositeDir(d1) = d2
    End Function

End Module