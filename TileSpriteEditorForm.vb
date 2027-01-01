Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Text
Imports System.Windows.Forms

Public Class TileSpriteEditorForm
    Inherits Form

    Private Enum EditorMode
        VramTiles = 0
        MunchAndSplatSprites = 1
        HoonosSprites = 2
    End Enum

    Private CurrentMode As EditorMode = EditorMode.VramTiles
    Private SelectedIndex As Integer = &HC3
    Private PixelGrid(7, 7) As Boolean
    Private CopiedBytes(7) As Byte
    Private HasCopied As Boolean = False

    ' Live Sprite Animation Timer & Frame Counter
    Private WithEvents AnimTimer As New Timer()
    Private AnimStep As Integer = 0

    ' Editable working copies of sprite tables
    Private EditDpcRt(95) As Byte
    Private EditDpcLt(95) As Byte
    Private EditDpcUp(95) As Byte
    Private EditDpcDn(95) As Byte
    Private EditSplat(87) As Byte
    Private EditDmonAll(1279) As Byte

    Private WithEvents CmbMode As New ComboBox()
    Private WithEvents PixelBox As New PictureBox()
    Private WithEvents PreviewBox As New PictureBox()
    Private WithEvents PaletteBox As New PictureBox()
    Private WithEvents BtnCopyTile As New Button()
    Private WithEvents BtnPasteTile As New Button()
    Private WithEvents BtnFlipH As New Button()
    Private WithEvents BtnFlipV As New Button()
    Private WithEvents BtnCopyBlock As New Button()
    Private WithEvents BtnCopySingle As New Button()
    Private LblInfo As New Label()
    Private LblPreview As New Label()

    Private ReadOnly TestLayout(,) As Byte = {
        {&HC5, &HC3, &HC3, &HC7, &HC3, &HC3, &HC7, &HC3, &HC3, &HC6},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HCD, &HC3, &HC3, &HCF, &HC3, &HC3, &HCF, &HC3, &HC3, &HCE},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HCD, &HC3, &HC3, &HCF, &HC3, &HC3, &HCF, &HC3, &HC3, &HCE},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HCC, &H20, &H20, &HCC, &H20, &H20, &HCC, &H20, &H20, &HCC},
        {&HC9, &HC3, &HC3, &HCB, &HC3, &HC3, &HCB, &HC3, &HC3, &HCA}
    }

    Public Sub New()
        InitializeComponent()
        Me.Text = "Munch Man - 8x8 Tile & Animated Sprite Pixel Editor"
        Me.ClientSize = New Size(1150, 865)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.KeyPreview = True
        Me.BackColor = Color.FromArgb(32, 32, 36)
        Me.ForeColor = Color.White

        Array.Copy(DPC2RT, EditDpcRt, 96)
        Array.Copy(DPC2LT, EditDpcLt, 96)
        Array.Copy(DPC2UP, EditDpcUp, 96)
        Array.Copy(DPC2DN, EditDpcDn, 96)
        Array.Copy(DSPLAT, EditSplat, 88)
        Array.Copy(DMON_ALL, EditDmonAll, 1280)

        CmbMode.Location = New Point(16, 12)
        CmbMode.Size = New Size(320, 26)
        CmbMode.DropDownStyle = ComboBoxStyle.DropDownList
        CmbMode.Items.AddRange(New Object() {
            "1. VRAM Tiles (>00..>FF & Chains)",
            "2. Munch-Man Sprites (RT/LT/UP/DN + Splat)",
            "3. All 20 Hoonos Sets (DMON01..DMON20)"
        })
        Me.Controls.Add(CmbMode)

        PixelBox.Location = New Point(16, 44)
        PixelBox.Size = New Size(320, 320)
        PixelBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PixelBox)

        PaletteBox.Location = New Point(356, 16)
        PaletteBox.Size = New Size(768, 768)
        PaletteBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PaletteBox)

        LblInfo.Location = New Point(16, 370)
        LblInfo.Size = New Size(320, 40)
        LblInfo.Font = New Font("Consolas", 9.0F)
        Me.Controls.Add(LblInfo)

        BtnCopyTile.Location = New Point(16, 414)
        BtnCopyTile.Size = New Size(76, 28)
        BtnCopyTile.BackColor = Color.FromArgb(65, 110, 75)
        BtnCopyTile.FlatStyle = FlatStyle.Flat
        BtnCopyTile.Text = "Copy"
        Me.Controls.Add(BtnCopyTile)

        BtnPasteTile.Location = New Point(97, 414)
        BtnPasteTile.Size = New Size(76, 28)
        BtnPasteTile.BackColor = Color.FromArgb(120, 85, 50)
        BtnPasteTile.FlatStyle = FlatStyle.Flat
        BtnPasteTile.Text = "Paste"
        Me.Controls.Add(BtnPasteTile)

        BtnFlipH.Location = New Point(178, 414)
        BtnFlipH.Size = New Size(76, 28)
        BtnFlipH.BackColor = Color.FromArgb(70, 70, 75)
        BtnFlipH.FlatStyle = FlatStyle.Flat
        BtnFlipH.Text = "Flip H"
        Me.Controls.Add(BtnFlipH)

        BtnFlipV.Location = New Point(259, 414)
        BtnFlipV.Size = New Size(77, 28)
        BtnFlipV.BackColor = Color.FromArgb(70, 70, 75)
        BtnFlipV.FlatStyle = FlatStyle.Flat
        BtnFlipV.Text = "Flip V"
        Me.Controls.Add(BtnFlipV)

        BtnCopySingle.Location = New Point(16, 448)
        BtnCopySingle.Size = New Size(155, 30)
        BtnCopySingle.BackColor = Color.FromArgb(70, 70, 75)
        BtnCopySingle.FlatStyle = FlatStyle.Flat
        BtnCopySingle.Text = "Copy 8-Byte Hex"
        Me.Controls.Add(BtnCopySingle)

        BtnCopyBlock.Location = New Point(181, 448)
        BtnCopyBlock.Size = New Size(155, 30)
        BtnCopyBlock.BackColor = Color.FromArgb(0, 120, 215)
        BtnCopyBlock.FlatStyle = FlatStyle.Flat
        BtnCopyBlock.Text = "Copy DCHAIN"
        Me.Controls.Add(BtnCopyBlock)

        LblPreview.Location = New Point(16, 486)
        LblPreview.Size = New Size(320, 20)
        LblPreview.Font = New Font("Consolas", 9.0F)
        LblPreview.Text = "10x10 Chain Test Box (Click tile to select):"
        Me.Controls.Add(LblPreview)

        PreviewBox.Location = New Point(16, 510)
        PreviewBox.Size = New Size(320, 320)
        PreviewBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PreviewBox)

        AnimTimer.Interval = 110
        AnimTimer.Start()

        CmbMode.SelectedIndex = 0
    End Sub

    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        AnimTimer.Stop()
        AnimTimer.Dispose()
        MyBase.OnFormClosed(e)
    End Sub

    Private Sub AnimTimer_Tick(sender As Object, e As EventArgs) Handles AnimTimer.Tick
        If CurrentMode <> EditorMode.VramTiles Then
            AnimStep = (AnimStep + 1) Mod 88
            PreviewBox.Invalidate()
        End If
    End Sub

    Private Sub CmbMode_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CmbMode.SelectedIndexChanged
        CurrentMode = CType(CmbMode.SelectedIndex, EditorMode)
        If CurrentMode = EditorMode.VramTiles Then
            SelectedIndex = &HC3
            BtnCopyBlock.Text = "Copy DCHAIN (>C3..>CF)"
            LblPreview.Text = "10x10 Chain Test Box (Click tile to select):"
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            SelectedIndex = 24 ' Default directly to DPC2UP Frame 0
            BtnCopyBlock.Text = "Copy Active Munch Array"
            LblPreview.Text = "Live Animation (RT / LT / UP / DN / SPLAT):"
        Else
            SelectedIndex = 0
            BtnCopyBlock.Text = "Copy DMON_ALL (1280B)"
            LblPreview.Text = "Live Animation (Selected Hoonos + All 20):"
        End If
        LoadSelectedIntoGrid(SelectedIndex)
    End Sub

    Private Function GetSlotBytes(slotIdx As Integer) As Byte()
        Dim buf(7) As Byte
        If CurrentMode = EditorMode.VramTiles Then
            Array.Copy(Vram, &H800 + (slotIdx And &HFF) * 8, buf, 0, 8)
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            If slotIdx < 12 Then
                Array.Copy(EditDpcRt, slotIdx * 8, buf, 0, 8)
            ElseIf slotIdx < 24 Then
                Array.Copy(EditDpcLt, (slotIdx - 12) * 8, buf, 0, 8)
            ElseIf slotIdx < 36 Then
                Array.Copy(EditDpcUp, (slotIdx - 24) * 8, buf, 0, 8)
            ElseIf slotIdx < 48 Then
                Array.Copy(EditDpcDn, (slotIdx - 36) * 8, buf, 0, 8)
            ElseIf slotIdx < 59 Then
                Array.Copy(EditSplat, (slotIdx - 48) * 8, buf, 0, 8)
            End If
        Else
            If slotIdx >= 0 AndAlso slotIdx < 160 Then
                Array.Copy(EditDmonAll, slotIdx * 8, buf, 0, 8)
            End If
        End If
        Return buf
    End Function

    Private Sub SetSlotBytes(slotIdx As Integer, buf As Byte())
        If CurrentMode = EditorMode.VramTiles Then
            Array.Copy(buf, 0, Vram, &H800 + (slotIdx And &HFF) * 8, 8)
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            If slotIdx < 12 Then
                Array.Copy(buf, 0, EditDpcRt, slotIdx * 8, 8)
                Array.Copy(buf, 0, DPC2RT, slotIdx * 8, 8)
            ElseIf slotIdx < 24 Then
                Array.Copy(buf, 0, EditDpcLt, (slotIdx - 12) * 8, 8)
                Array.Copy(buf, 0, DPC2LT, (slotIdx - 12) * 8, 8)
            ElseIf slotIdx < 36 Then
                Array.Copy(buf, 0, EditDpcUp, (slotIdx - 24) * 8, 8)
                Array.Copy(buf, 0, DPC2UP, (slotIdx - 24) * 8, 8)
            ElseIf slotIdx < 48 Then
                Array.Copy(buf, 0, EditDpcDn, (slotIdx - 36) * 8, 8)
                Array.Copy(buf, 0, DPC2DN, (slotIdx - 36) * 8, 8)
            ElseIf slotIdx < 59 Then
                Array.Copy(buf, 0, EditSplat, (slotIdx - 48) * 8, 8)
                Array.Copy(buf, 0, DSPLAT, (slotIdx - 48) * 8, 8)
                Array.Copy(buf, 0, Vram, &H600 + (slotIdx - 48) * 8, 8)
            End If
        Else
            If slotIdx >= 0 AndAlso slotIdx < 160 Then
                Array.Copy(buf, 0, EditDmonAll, slotIdx * 8, 8)
                Array.Copy(buf, 0, DMON_ALL, slotIdx * 8, 8)
            End If
        End If
    End Sub

    Private Function GetMaxSlots() As Integer
        If CurrentMode = EditorMode.VramTiles Then Return 256
        If CurrentMode = EditorMode.MunchAndSplatSprites Then Return 59
        Return 160
    End Function

    Private Sub LoadSelectedIntoGrid(slotIdx As Integer)
        If slotIdx < 0 OrElse slotIdx >= GetMaxSlots() Then Return
        SelectedIndex = slotIdx
        Dim buf As Byte() = GetSlotBytes(slotIdx)
        For r As Integer = 0 To 7
            Dim rowBits As Byte = buf(r)
            For c As Integer = 0 To 7
                PixelGrid(c, r) = ((rowBits And (&H80 >> c)) <> 0)
            Next
        Next
        UpdateInfoLabel()
        PixelBox.Invalidate()
        PaletteBox.Invalidate()
        PreviewBox.Invalidate()
    End Sub
    Private Sub SaveGridToSlot()
        Dim buf(7) As Byte
        For r As Integer = 0 To 7
            Dim rowBits As Byte = 0
            For c As Integer = 0 To 7
                If PixelGrid(c, r) Then
                    rowBits = rowBits Or CByte(&H80 >> c)
                End If
            Next
            buf(r) = rowBits
        Next
        SetSlotBytes(SelectedIndex, buf)
        UpdateInfoLabel()
        PixelBox.Invalidate()
        PaletteBox.Invalidate()
        PreviewBox.Invalidate()
    End Sub
    Private Sub UpdateInfoLabel()
        Dim titleStr As String
        If CurrentMode = EditorMode.VramTiles Then
            titleStr = String.Format("Tile >{0:X2}", SelectedIndex)
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            If SelectedIndex < 12 Then
                titleStr = String.Format("DPC2RT Subframe {0}", SelectedIndex)
            ElseIf SelectedIndex < 24 Then
                titleStr = String.Format("DPC2LT Subframe {0}", SelectedIndex - 12)
            ElseIf SelectedIndex < 36 Then
                titleStr = String.Format("DPC2UP Subframe {0}", SelectedIndex - 24)
            ElseIf SelectedIndex < 48 Then
                titleStr = String.Format("DPC2DN Subframe {0}", SelectedIndex - 36)
            Else
                titleStr = String.Format("DSPLAT Frame {0}", SelectedIndex - 48)
            End If
        Else
            titleStr = String.Format("Hoonos #{0:D2} Frame {1}", (SelectedIndex \ 8) + 1, SelectedIndex Mod 8)
        End If
        Dim clipNote As String = If(HasCopied, " | Clip Ready (Ctrl+V)", " | Ctrl+C: Copy")
        LblInfo.Text = titleStr & clipNote & vbCrLf & "Left-Click: Set | Right-Click: Clear"
    End Sub
    Private Sub PixelBox_Paint(sender As Object, e As PaintEventArgs) Handles PixelBox.Paint
        Dim fgCol As Color = TmsPalette(&H3)
        Dim bgCol As Color = Color.White
        If CurrentMode = EditorMode.VramTiles Then
            Dim colorByte As Byte = Vram(&H380 + (SelectedIndex >> 3))
            Dim fgIdx As Integer = (colorByte >> 4) And &HF
            Dim bgIdx As Integer = colorByte And &HF
            fgCol = If(fgIdx = 0, Color.Red, TmsPalette(fgIdx))
            bgCol = If(bgIdx = 0, Color.White, TmsPalette(bgIdx))
        ElseIf CurrentMode = EditorMode.HoonosSprites Then
            fgCol = TmsPalette(&H8)
        End If
        Using fgBrush As New SolidBrush(fgCol), bgBrush As New SolidBrush(bgCol), gridPen As New Pen(Color.FromArgb(90, 128, 128, 128))
            For r As Integer = 0 To 7
                For c As Integer = 0 To 7
                    e.Graphics.FillRectangle(If(PixelGrid(c, r), fgBrush, bgBrush), c * 40, r * 40, 40, 40)
                    e.Graphics.DrawRectangle(gridPen, c * 40, r * 40, 40, 40)
                Next
            Next
        End Using
    End Sub
    Private Sub PreviewBox_Paint(sender As Object, e As PaintEventArgs) Handles PreviewBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        Using bgBrush As New SolidBrush(Color.White), hiPen As New Pen(Color.Lime, 2), lblFont As New Font("Consolas", 8.5F, FontStyle.Bold), lblBrush As New SolidBrush(Color.DimGray)
            e.Graphics.FillRectangle(bgBrush, 0, 0, 320, 320)
            If CurrentMode = EditorMode.VramTiles Then
                Using fgBrush As New SolidBrush(TmsPalette(&H8))
                    For r As Integer = 0 To 9
                        For c As Integer = 0 To 9
                            Dim ch As Byte = TestLayout(r, c)
                            If ch <> &H20 Then
                                Draw8x8(e.Graphics, GetSlotBytes(ch), fgBrush, c * 32, r * 32, 4)
                            End If
                            If ch = SelectedIndex Then
                                e.Graphics.DrawRectangle(hiPen, c * 32 + 1, r * 32 + 1, 30, 30)
                            End If
                        Next
                    Next
                End Using
            ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
                ' Live animated 8x scale (64x64) Munch-Man in all 4 directions + Splat meltdown
                Dim chompSeq As Integer() = {0, 1, 2, 2}
                Dim mFrame As Integer = chompSeq(AnimStep Mod 4)
                Dim splatFrame As Integer = AnimStep Mod 11
                Using greenBrush As New SolidBrush(TmsPalette(&H3)), redBrush As New SolidBrush(TmsPalette(&H8))
                    ' Top row: Right, Left, Up, Down animating continuously
                    e.Graphics.DrawString("RIGHT", lblFont, lblBrush, 18, 10)
                    Draw8x8(e.Graphics, GetSlotBytes(0 + mFrame), greenBrush, 12, 28, 8)
                    e.Graphics.DrawString("LEFT", lblFont, lblBrush, 102, 10)
                    Draw8x8(e.Graphics, GetSlotBytes(12 + mFrame), greenBrush, 92, 28, 8)
                    e.Graphics.DrawString("UP", lblFont, lblBrush, 190, 10)
                    Draw8x8(e.Graphics, GetSlotBytes(24 + mFrame), greenBrush, 172, 28, 8)
                    e.Graphics.DrawString("DOWN", lblFont, lblBrush, 260, 10)
                    Draw8x8(e.Graphics, GetSlotBytes(36 + mFrame), greenBrush, 248, 28, 8)
                    ' Bottom row: Splat meltdown animation + enlarged live preview of active slot
                    e.Graphics.DrawString("SPLAT MELTDOWN", lblFont, lblBrush, 24, 140)
                    Draw8x8(e.Graphics, GetSlotBytes(48 + splatFrame), greenBrush, 44, 162, 10)
                    e.Graphics.DrawString("ACTIVE DIR", lblFont, lblBrush, 196, 140)
                    Dim activeBase As Integer = (SelectedIndex \ 12) * 12
                    If activeBase < 48 Then
                        Draw8x8(e.Graphics, GetSlotBytes(activeBase + mFrame), redBrush, 192, 162, 10)
                    Else
                        Draw8x8(e.Graphics, GetSlotBytes(48 + splatFrame), redBrush, 192, 162, 10)
                    End If
                End Using
            Else
                ' Live 8-frame animation for the selected Hoonos + all 20 Hoonos animating simultaneously!
                Dim monIdx As Integer = SelectedIndex \ 8
                Dim monBaseSlot As Integer = monIdx * 8
                Dim liveFrame As Integer = AnimStep Mod 8
                Using redBrush As New SolidBrush(TmsPalette(&H8)), blueBrush As New SolidBrush(TmsPalette(&H4))
                    e.Graphics.DrawString(String.Format("ACTIVE HOONOS #{0:D2} (8-FRAME LOOP):", monIdx + 1), lblFont, lblBrush, 12, 8)
                    Draw8x8(e.Graphics, GetSlotBytes(monBaseSlot + liveFrame), redBrush, 120, 26, 10)
                    e.Graphics.DrawString("ALL 20 HOONOS LIVE (CLICK TO SELECT):", lblFont, lblBrush, 12, 122)
                    For m As Integer = 0 To 19
                        Dim c As Integer = m Mod 5
                        Dim r As Integer = m \ 5
                        Dim dx As Integer = 16 + c * 60
                        Dim dy As Integer = 142 + r * 44
                        Draw8x8(e.Graphics, GetSlotBytes(m * 8 + liveFrame), If(m = monIdx, redBrush, blueBrush), dx + 8, dy + 4, 4)
                        If m = monIdx Then
                            e.Graphics.DrawRectangle(hiPen, dx + 4, dy, 40, 40)
                        End If
                    Next
                End Using
            End If
        End Using
    End Sub
    Private Sub Draw8x8(g As Graphics, buf As Byte(), br As Brush, dx As Integer, dy As Integer, scale As Integer)
        For py As Integer = 0 To 7
            Dim rowBits As Byte = buf(py)
            For px As Integer = 0 To 7
                If (rowBits And (&H80 >> px)) <> 0 Then
                    g.FillRectangle(br, dx + px * scale, dy + py * scale, scale, scale)
                End If
            Next
        Next
    End Sub
    Private Sub PreviewBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PreviewBox.MouseDown
        If CurrentMode = EditorMode.VramTiles Then
            Dim c As Integer = e.X \ 32
            Dim r As Integer = e.Y \ 32
            If c >= 0 AndAlso c < 10 AndAlso r >= 0 AndAlso r < 10 Then
                Dim clickedTile As Byte = TestLayout(r, c)
                If clickedTile <> &H20 Then LoadSelectedIntoGrid(clickedTile)
            End If
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            If e.Y < 120 Then
                Dim dirIdx As Integer = Math.Min(3, Math.Max(0, e.X \ 80))
                LoadSelectedIntoGrid(dirIdx * 12)
            ElseIf e.X < 160 Then
                LoadSelectedIntoGrid(48)
            End If
        Else
            If e.Y >= 140 Then
                Dim c As Integer = (e.X - 16) \ 60
                Dim r As Integer = (e.Y - 142) \ 44
                Dim m As Integer = r * 5 + c
                If c >= 0 AndAlso c < 5 AndAlso m >= 0 AndAlso m < 20 Then
                    LoadSelectedIntoGrid(m * 8)
                End If
            End If
        End If
    End Sub
    Private Sub PaletteBox_Paint(sender As Object, e As PaintEventArgs) Handles PaletteBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        Dim maxCount As Integer = GetMaxSlots()
        For idx As Integer = 0 To maxCount - 1
            Dim c As Integer = idx Mod 16
            Dim r As Integer = idx \ 16
            Dim fgCol As Color = TmsPalette(&H3)
            Dim bgCol As Color = Color.White
            If CurrentMode = EditorMode.VramTiles Then
                Dim colorByte As Byte = Vram(&H380 + (idx >> 3))
                Dim fgIdx As Integer = (colorByte >> 4) And &HF
                Dim bgIdx As Integer = colorByte And &HF
                fgCol = If(fgIdx = 0, Color.White, TmsPalette(fgIdx))
                bgCol = If(bgIdx = 0, Color.White, TmsPalette(bgIdx))
            ElseIf CurrentMode = EditorMode.HoonosSprites Then
                fgCol = TmsPalette(&H8)
            End If
            Using bgBrush As New SolidBrush(bgCol), fgBrush As New SolidBrush(fgCol)
                e.Graphics.FillRectangle(bgBrush, c * 48, r * 48, 48, 48)
                Draw8x8(e.Graphics, GetSlotBytes(idx), fgBrush, c * 48, r * 48, 6)
            End Using
        Next
        Using gridPen As New Pen(Color.FromArgb(55, 100, 100, 100))
            For i As Integer = 0 To 16
                e.Graphics.DrawLine(gridPen, i * 48, 0, i * 48, 768)
                e.Graphics.DrawLine(gridPen, 0, i * 48, 768, i * 48)
            Next
        End Using
        Dim selC As Integer = SelectedIndex Mod 16
        Dim selR As Integer = SelectedIndex \ 16
        Using selPen As New Pen(Color.Lime, 3)
            e.Graphics.DrawRectangle(selPen, selC * 48, selR * 48, 48, 48)
        End Using
    End Sub
    Private Sub HandlePixelMouse(e As MouseEventArgs)
        Dim c As Integer = e.X \ 40
        Dim r As Integer = e.Y \ 40
        If c < 0 OrElse c > 7 OrElse r < 0 OrElse r > 7 Then Return
        If e.Button = MouseButtons.Left Then
            PixelGrid(c, r) = True
            SaveGridToSlot()
        ElseIf e.Button = MouseButtons.Right Then
            PixelGrid(c, r) = False
            SaveGridToSlot()
        End If
    End Sub
    Private Sub PixelBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PixelBox.MouseDown
        HandlePixelMouse(e)
    End Sub
    Private Sub PixelBox_MouseMove(sender As Object, e As MouseEventArgs) Handles PixelBox.MouseMove
        HandlePixelMouse(e)
    End Sub
    Private Sub PaletteBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PaletteBox.MouseDown
        Dim c As Integer = e.X \ 48
        Dim r As Integer = e.Y \ 48
        Dim idx As Integer = r * 16 + c
        If c >= 0 AndAlso c < 16 AndAlso idx < GetMaxSlots() Then
            LoadSelectedIntoGrid(idx)
        End If
    End Sub
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If e.Control AndAlso e.KeyCode = Keys.C Then
            CopiedBytes = GetSlotBytes(SelectedIndex)
            HasCopied = True
            UpdateInfoLabel()
            e.Handled = True
        ElseIf e.Control AndAlso e.KeyCode = Keys.V Then
            If HasCopied Then
                SetSlotBytes(SelectedIndex, CopiedBytes)
                LoadSelectedIntoGrid(SelectedIndex)
            End If
            e.Handled = True
        End If
    End Sub
    Private Sub BtnCopyTile_Click(sender As Object, e As EventArgs) Handles BtnCopyTile.Click
        CopiedBytes = GetSlotBytes(SelectedIndex)
        HasCopied = True
        UpdateInfoLabel()
    End Sub
    Private Sub BtnPasteTile_Click(sender As Object, e As EventArgs) Handles BtnPasteTile.Click
        If HasCopied Then
            SetSlotBytes(SelectedIndex, CopiedBytes)
            LoadSelectedIntoGrid(SelectedIndex)
        End If
    End Sub
    Private Sub BtnFlipH_Click(sender As Object, e As EventArgs) Handles BtnFlipH.Click
        For r As Integer = 0 To 7
            For c As Integer = 0 To 3
                Dim tmp As Boolean = PixelGrid(c, r)
                PixelGrid(c, r) = PixelGrid(7 - c, r)
                PixelGrid(7 - c, r) = tmp
            Next
        Next
        SaveGridToSlot()
    End Sub
    Private Sub BtnFlipV_Click(sender As Object, e As EventArgs) Handles BtnFlipV.Click
        For r As Integer = 0 To 3
            For c As Integer = 0 To 7
                Dim tmp As Boolean = PixelGrid(c, r)
                PixelGrid(c, r) = PixelGrid(c, 7 - r)
                PixelGrid(c, 7 - r) = tmp
            Next
        Next
        SaveGridToSlot()
    End Sub
    Private Sub BtnCopySingle_Click(sender As Object, e As EventArgs) Handles BtnCopySingle.Click
        Dim sb As New StringBuilder()
        Dim buf As Byte() = GetSlotBytes(SelectedIndex)
        For r As Integer = 0 To 7
            sb.AppendFormat("{0:X2}", buf(r))
            If r < 7 Then sb.Append(" ")
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied 8-byte pattern: " & sb.ToString(), "Sprite & Tile Editor")
    End Sub
    Private Sub BtnCopyBlock_Click(sender As Object, e As EventArgs) Handles BtnCopyBlock.Click
        Dim sb As New StringBuilder()
        If CurrentMode = EditorMode.VramTiles Then
            sb.AppendLine("    Public ReadOnly DCHAIN As Byte() = HexToBytes(")
            For code As Integer = &HC3 To &HCF
                sb.Append("        """)
                Dim buf As Byte() = GetSlotBytes(code)
                For r As Integer = 0 To 7
                    sb.AppendFormat("{0:X2}", buf(r))
                    If r < 7 Then sb.Append(" ")
                Next
                sb.AppendLine(If(code < &HCF, """ &", """)"))
            Next
            Clipboard.SetText(sb.ToString())
            MessageBox.Show("Copied DCHAIN (>C3..>CF) to clipboard!", "Sprite & Tile Editor")
        ElseIf CurrentMode = EditorMode.MunchAndSplatSprites Then
            Dim arrName As String
            Dim srcArr As Byte()
            If SelectedIndex < 12 Then
                arrName = "DPC2RT" : srcArr = EditDpcRt
            ElseIf SelectedIndex < 24 Then
                arrName = "DPC2LT" : srcArr = EditDpcLt
            ElseIf SelectedIndex < 36 Then
                arrName = "DPC2UP" : srcArr = EditDpcUp
            ElseIf SelectedIndex < 48 Then
                arrName = "DPC2DN" : srcArr = EditDpcDn
            Else
                arrName = "DSPLAT" : srcArr = EditSplat
            End If
            sb.AppendLine("    Public ReadOnly " & arrName & " As Byte() = HexToBytes(")
            Dim rows As Integer = srcArr.Length \ 16
            For r As Integer = 0 To rows - 1
                sb.Append("        """)
                For b As Integer = 0 To 15
                    sb.AppendFormat("{0:X2}", srcArr(r * 16 + b))
                    If b < 15 Then sb.Append(" ")
                Next
                sb.AppendLine(If(r < rows - 1, """ &", """)"))
            Next
            Clipboard.SetText(sb.ToString())
            MessageBox.Show("Copied " & arrName & " (" & srcArr.Length & " bytes) to clipboard!", "Sprite & Tile Editor")
        Else
            sb.AppendLine("    Public ReadOnly DMON_ALL As Byte() = HexToBytes(")
            For m As Integer = 0 To 39
                sb.Append("        """)
                For b As Integer = 0 To 31
                    sb.AppendFormat("{0:X2}", EditDmonAll(m * 32 + b))
                    If b < 31 Then sb.Append(" ")
                Next
                sb.AppendLine(If(m < 39, """ &", """)"))
            Next
            Clipboard.SetText(sb.ToString())
            MessageBox.Show("Copied DMON_ALL (1,280 bytes) to clipboard!", "Sprite & Tile Editor")
        End If
    End Sub

End Class