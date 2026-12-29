Imports System.Drawing.Drawing2D
Imports System.Runtime.InteropServices
Imports System.Threading

Public Class GameForm
    Inherits Form

    ' Native TI-99/4A virtual screen buffer (256x192)
    Private VirtualScreen As New Bitmap(256, 192, Imaging.PixelFormat.Format32bppPArgb)
    Private VirtualGfx As Graphics

    ' High-precision 60 Hz timing state
    Private ReadOnly GameClock As New Stopwatch()
    Private ReadOnly TargetTickDuration As TimeSpan = TimeSpan.FromTicks(TimeSpan.TicksPerSecond \ 60) ' ~16.6667 ms
    Private LastFrameTime As TimeSpan = TimeSpan.Zero
    Private Accumulator As TimeSpan = TimeSpan.Zero
    Private IsRunning As Boolean = False

    ' Win32 PeekMessage to check if Windows has pending input/paint events
    <StructLayout(LayoutKind.Sequential)>
    Private Structure NativeMessage
        Public Handle As IntPtr
        Public Message As UInteger
        Public WParameter As IntPtr
        Public LParameter As IntPtr
        Public Time As UInteger
        Public Location As Point
    End Structure

    <DllImport("user32.dll")>
    Private Shared Function PeekMessage(ByRef message As NativeMessage, handle As IntPtr, filterMin As UInteger, filterMax As UInteger, flags As UInteger) As Boolean
    End Function

    Private ReadOnly Property AppStillIdle As Boolean
        Get
            Dim msg As NativeMessage
            Return Not PeekMessage(msg, IntPtr.Zero, 0, 0, 0)
        End Get
    End Property

    Public Sub New()
        Me.DoubleBuffered = True
        Me.BackColor = Color.Black
        Me.Text = "Munch Man (TI-99/4A)"
        Me.ClientSize = New Size(256 * 5, 192 * 5)

        VirtualGfx = Graphics.FromImage(VirtualScreen)
        VirtualGfx.InterpolationMode = InterpolationMode.NearestNeighbor
        VirtualGfx.PixelOffsetMode = PixelOffsetMode.Half
    End Sub

    Private ShowingTitle As Boolean = True

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)

        ' 1. Verify all hex tables in MunchData.vb loaded with exact byte lengths
        ValidateAllRomData()

        ' 2. Populate the 16 KB virtual TI-99/4A VRAM (tiles, colors, sprites)
        InitializeMunchVdp()

        ' 3. Load the Title Screen into VDP Screen Image Table (address 0)
        StartTitleAnimation()

        ' Start the 60 Hz game loop
        IsRunning = True
        GameClock.Start()
        LastFrameTime = GameClock.Elapsed
        AddHandler Application.Idle, AddressOf OnApplicationIdle
    End Sub

    Private Sub LoadTitleScreenPreview()
        ' White backdrop (>FF) with Light Green beveled border (>B0..>B7) per TILSCN (Pages 34-35)
        VdpReg7 = &HFF
        VdpWriteByte(&H384, &H1F) ' Space (>20) = Black on White
        VdpFill(&H386, &H13, 6)   ' Text & digits (>30..>5F) = Black on Light Green bar

        ' Monster letter colors for "M U N C H   M A N"
        VdpWriteByte(&H38E, &H3F) ' >70 (M): Light Green Munch-Man
        VdpWriteByte(&H38C, &HAF) ' >60 (U): Dark Yellow Monster A
        VdpWriteByte(&H390, &H1F) ' >80 (N): Black Monster B
        VdpWriteByte(&H394, &H8F) ' >A0 (C): Medium Red Monster C
        VdpWriteByte(&H39D, &HDF) ' >E8 (H): Magenta Monster D
        VdpWriteByte(&H39E, &H4F) ' >F0 (A): Dark Blue Monster E
        VdpWriteByte(&H39F, &H1F) ' >F8 (N): Black Monster F

        ' 3. Border & beveled corner colors (>B0..>B7 at &H396 = Light Green FG on White BG)
        VdpWrite(0, TITLES, 768)
        VdpWriteByte(&H300, &HD0)

        ' Load Munch-Man (>70) and Monsters A-F (>60, >80, >A0, >E8, >F0, >F8) into VRAM
        VdpWrite(&HB80, DPC2RT, 8)
        Dim monBuf(7) As Byte
        Array.Copy(DMON_ALL, 0 * 64, monBuf, 0, 8) : VdpWrite(&HB00, monBuf, 8) ' >60: DMONA
        Array.Copy(DMON_ALL, 1 * 64, monBuf, 0, 8) : VdpWrite(&HC00, monBuf, 8) ' >80: DMONB
        Array.Copy(DMON_ALL, 2 * 64, monBuf, 0, 8) : VdpWrite(&HD00, monBuf, 8) ' >A0: DMONC
        Array.Copy(DMON_ALL, 3 * 64, monBuf, 0, 8) : VdpWrite(&HF40, monBuf, 8) ' >E8: DMOND
        Array.Copy(DMON_ALL, 4 * 64, monBuf, 0, 8) : VdpWrite(&HF80, monBuf, 8) ' >F0: DMONE
        Array.Copy(DMON_ALL, 5 * 64, monBuf, 0, 8) : VdpWrite(&HFC0, monBuf, 8) ' >F8: DMONF

        ' Blank out >5D ('('), >5E (')'), and >5F ('-') so both text bars are solid green
        VdpFill(&HAE8, 0, 24)

        ' Copy the 768-byte Title Screen map to VRAM >0000 and hide sprites
        VdpWrite(0, TITLES, 768)

        ' Copy the 768-byte Title Screen map to VRAM >0000 and hide sprites
        VdpWrite(0, TITLES, 768)
        VdpWriteByte(&H300, &HD0)
    End Sub

    Private Sub LoadMazePreview()
        ' Set White backdrop (>FF) and maze colors per NOYOUR / INIT03 (Pages 23, 33)
        VdpReg7 = &HFF
        VdpFill(&H380, &H4F, 6)   ' Dark Blue maze walls
        VdpFill(&H386, &H1F, 6)   ' Black text on white
        VdpFill(&H38D, &H3F, 9)   ' Light Green energizers
        VdpFill(&H396, &H4F, 4)   ' Characters >B0..>BF: Dark Blue on White (Hoonos pen walls!)
        VdpWriteByte(&H398, &H8F) ' Medium Red chain links
        VdpWriteByte(&H399, &H8F)
        VdpWriteByte(&H39C, &H4F)
        VdpWriteByte(&H39D, &H4F)

        ' Clear top 2 score rows (64 blanks) and write the 704-byte Maze at VRAM >0040 (64)
        VdpFill(0, &H20, 64)
        VdpWrite(64, SCREEN, 704)

        ' Load Munch-Man and Monster A sprites into VRAM >0400 and >04C0
        VdpWrite(&H400, DPC2RT, 24)
        VdpWrite(&H4C0, DMON_ALL, 64)

        ' Place Munch-Man + 4 Hoonos at their starting coordinates (Page 7: SABMAN..SABMN3)
        VdpWrite(&H300, HexToBytes(
            "5F 80 80 03" &
            "4F 50 98 08" &
            "6F 50 98 04" &
            "4F A8 98 0D" &
            "6F A8 98 0A" &
            "D0 00 00 00"))
    End Sub

    ' Press SPACEBAR to toggle between the Title Screen and the Maze preview
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)

        If e.KeyCode = Keys.F12 AndAlso Not ShowingTitle Then
            Using editor As New MazeEditorForm()
                editor.ShowDialog(Me)
            End Using
            Me.Invalidate()
            Return
        End If

        If e.KeyCode = Keys.F11 AndAlso Not ShowingTitle Then
            Using tileEd As New TileSpriteEditorForm()
                tileEd.ShowDialog(Me)
            End Using
            Me.Invalidate()
            Return
        End If

        If e.KeyCode = Keys.F10 AndAlso Not ShowingTitle Then
            Using engEd As New EnergizerEditorForm()
                engEd.ShowDialog(Me)
            End Using
            Me.Invalidate()
            Return
        End If

        If ShowingTitle Then
            TriggerTitleKeyPress()
            Return
        End If

        ' Pressing ANY key during Demo Mode immediately exits Demo and starts a real game!
        If IsDemoMode Then
            StopSound()
            StartNewGame(demoMode:=False)
            Return
        End If

        If CurrentState = GameState.GameOver Then
            StartNewGame(demoMode:=False)
            Return
        End If

        If e.KeyCode = Keys.P Then
            TogglePause()
            Me.Invalidate()
            Return
        End If

        Select Case e.KeyCode
            Case Keys.Up, Keys.W : BufferDirectionInput(Direction.Up)
            Case Keys.Down, Keys.S, Keys.X : BufferDirectionInput(Direction.Down)
            Case Keys.Left, Keys.A : BufferDirectionInput(Direction.Left)
            Case Keys.Right, Keys.D : BufferDirectionInput(Direction.Right)
            Case Keys.Escape
                StopSound()
                ShowingTitle = True
                StartTitleAnimation()
        End Select
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        IsRunning = False
        RemoveHandler Application.Idle, AddressOf OnApplicationIdle
        GameClock.Stop()
        VirtualGfx.Dispose()
        VirtualScreen.Dispose()
        MyBase.OnFormClosing(e)
    End Sub

    Private Sub OnApplicationIdle(sender As Object, e As EventArgs)
        While IsRunning AndAlso AppStillIdle
            Dim currentTime As TimeSpan = GameClock.Elapsed
            Dim frameTime As TimeSpan = currentTime - LastFrameTime
            LastFrameTime = currentTime

            ' Clamp huge spikes (e.g., dragging the window or hitting a breakpoint)
            If frameTime > TimeSpan.FromMilliseconds(250) Then
                frameTime = TimeSpan.FromMilliseconds(250)
            End If

            Accumulator += frameTime
            Dim needsRender As Boolean = False

            ' Step game logic in exact 1/60th second (VBLANK) increments
            While Accumulator >= TargetTickDuration
                UpdateGameTick()
                Accumulator -= TargetTickDuration
                needsRender = True
            End While

            If needsRender Then
                RenderGameFrame(VirtualGfx)
                Me.Invalidate() ' Trigger OnPaint to blit VirtualScreen to the window
            Else
                ' Yield CPU slightly so we don't peg a core at 100% while waiting for the next tick
                Thread.Sleep(1)
            End If
        End While
    End Sub

    ' =========================================================================
    ' TI-99/4A 60 Hz VBLANK Logic Step (Runs strictly 60 times per second)
    ' =========================================================================
    Private Sub UpdateGameTick()
        If ShowingTitle Then
            UpdateTitleTick()

            If ReadyToStartGame Then
                ShowingTitle = False
                StartNewGame(demoMode:=False)
            ElseIf ReadyForDemoMode Then
                ShowingTitle = False
                StartNewGame(demoMode:=True)
            End If
        Else
            UpdateGameplayTick()

            ' Demo games return to the title screen after demo game-over.
            ' Normal games remain in the game-over/high-score flow.
            If CurrentState = GameState.GameOver AndAlso IsDemoMode Then
                ShowingTitle = True
                StartTitleAnimation()
            End If
        End If
    End Sub

    ' =========================================================================
    ' 2. Render 256x192 Virtual Frame (Runs only when a new tick has occurred)
    ' =========================================================================
    Private Sub RenderGameFrame(g As Graphics)
        RenderVdpFrame(VirtualScreen)
    End Sub

    ' =========================================================================
    ' 3. Scale VirtualScreen to 2K/4K Window via NearestNeighbor
    ' =========================================================================
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim scaleX As Integer = Math.Max(1, Me.ClientSize.Width \ 256)
        Dim scaleY As Integer = Math.Max(1, Me.ClientSize.Height \ 192)
        Dim scale As Integer = Math.Min(scaleX, scaleY)

        Dim destW As Integer = 256 * scale
        Dim destH As Integer = 192 * scale
        Dim destX As Integer = (Me.ClientSize.Width - destW) \ 2
        Dim destY As Integer = (Me.ClientSize.Height - destH) \ 2

        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half
        e.Graphics.DrawImage(VirtualScreen, New Rectangle(destX, destY, destW, destH))
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        Me.Invalidate()
    End Sub

    Private Sub InitializeComponent()
        Me.SuspendLayout()
        '
        'GameForm
        '
        Me.ClientSize = New System.Drawing.Size(120, 59)
        Me.Name = "GameForm"
        Me.ResumeLayout(False)

    End Sub
End Class
