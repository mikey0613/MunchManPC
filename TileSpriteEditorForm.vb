Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Text
Imports System.Windows.Forms

Public Class TileSpriteEditorForm
    Inherits Form

    Private SelectedChar As Byte = &HC3
    Private PixelGrid(7, 7) As Boolean

    Private WithEvents PixelBox As New PictureBox()
    Private WithEvents PreviewBox As New PictureBox()
    Private WithEvents PaletteBox As New PictureBox()
    Private WithEvents BtnCopyChain As New Button()
    Private WithEvents BtnCopySingle As New Button()
    Private LblInfo As New Label()
    Private LblPreview As New Label()

    ' 10x10 Chain Test Layout showing every corner, straight segment, T-junction, and cross:
    ' >C5=Top-Left, >C3=Horiz, >C7=Top-T, >C6=Top-Right, >CC=Vert,
    ' >CD=Left-T, >CF=4-Way Cross, >CE=Right-T, >C9=Bot-Left, >CB=Bot-T, >CA=Bot-Right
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
        Me.Text = "Munch Man - 8x8 Tile & Chain Pixel Editor"
        Me.ClientSize = New Size(1150, 815)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.BackColor = Color.FromArgb(32, 32, 36)
        Me.ForeColor = Color.White

        ' Enlarged 8x8 Pixel Grid (320 x 320 -> 40x40 per pixel)
        PixelBox.Location = New Point(16, 16)
        PixelBox.Size = New Size(320, 320)
        PixelBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PixelBox)

        ' Doubled 16x16 VRAM Character Selector (768 x 768 -> 48x48 per tile, 6x scale)
        PaletteBox.Location = New Point(356, 16)
        PaletteBox.Size = New Size(768, 768)
        PaletteBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PaletteBox)

        LblInfo.Location = New Point(16, 342)
        LblInfo.Size = New Size(320, 44)
        LblInfo.Font = New Font("Consolas", 9.5F)
        Me.Controls.Add(LblInfo)

        BtnCopySingle.Location = New Point(16, 390)
        BtnCopySingle.Size = New Size(155, 32)
        BtnCopySingle.BackColor = Color.FromArgb(70, 70, 75)
        BtnCopySingle.FlatStyle = FlatStyle.Flat
        BtnCopySingle.Text = "Copy 1 Tile Hex"
        Me.Controls.Add(BtnCopySingle)

        BtnCopyChain.Location = New Point(181, 390)
        BtnCopyChain.Size = New Size(155, 32)
        BtnCopyChain.BackColor = Color.FromArgb(0, 120, 215)
        BtnCopyChain.FlatStyle = FlatStyle.Flat
        BtnCopyChain.Text = "Copy DCHAIN (>C3..>CF)"
        Me.Controls.Add(BtnCopyChain)

        LblPreview.Location = New Point(16, 432)
        LblPreview.Size = New Size(320, 20)
        LblPreview.Font = New Font("Consolas", 9.0F)
        LblPreview.Text = "10x10 Chain Test Box (Click tile to select):"
        Me.Controls.Add(LblPreview)

        ' 10x10 Live Chain Test Box (320 x 320 -> 32x32 per tile, 4x scale)
        PreviewBox.Location = New Point(16, 456)
        PreviewBox.Size = New Size(320, 320)
        PreviewBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PreviewBox)

        LoadCharIntoGrid(SelectedChar)
    End Sub

    Private Sub LoadCharIntoGrid(charCode As Byte)
        SelectedChar = charCode
        Dim patBase As Integer = &H800 + (CInt(charCode) * 8)
        For r As Integer = 0 To 7
            Dim rowBits As Byte = Vram(patBase + r)
            For c As Integer = 0 To 7
                PixelGrid(c, r) = ((rowBits And (&H80 >> c)) <> 0)
            Next
        Next
        UpdateInfoLabel()
        PixelBox.Invalidate()
        PaletteBox.Invalidate()
        PreviewBox.Invalidate()
    End Sub

    Private Sub SaveGridToVram()
        Dim patBase As Integer = &H800 + (CInt(SelectedChar) * 8)
        For r As Integer = 0 To 7
            Dim rowBits As Byte = 0
            For c As Integer = 0 To 7
                If PixelGrid(c, r) Then
                    rowBits = rowBits Or CByte(&H80 >> c)
                End If
            Next
            Vram(patBase + r) = rowBits
        Next
        UpdateInfoLabel()
        PixelBox.Invalidate()
        PaletteBox.Invalidate()
        PreviewBox.Invalidate()
    End Sub

    Private Sub UpdateInfoLabel()
        Dim sb As New StringBuilder()
        Dim patBase As Integer = &H800 + (CInt(SelectedChar) * 8)
        For r As Integer = 0 To 7
            sb.AppendFormat("{0:X2}", Vram(patBase + r))
            If r < 7 Then sb.Append(" ")
        Next
        LblInfo.Text = String.Format("Tile >{0:X2} (Bits: {1})" & vbCrLf & "Left-Click: Set | Right-Click: Clear",
                                     SelectedChar, GetChainMaskDesc(SelectedChar))
    End Sub

    Private Function GetChainMaskDesc(code As Byte) As String
        If code < &HC0 OrElse code > &HCF Then Return "N/A"
        Dim m As Integer = code And &HF
        Dim parts As New List(Of String)()
        If (m And 8) <> 0 Then parts.Add("Up")
        If (m And 4) <> 0 Then parts.Add("Down")
        If (m And 2) <> 0 Then parts.Add("Left")
        If (m And 1) <> 0 Then parts.Add("Right")
        Return If(parts.Count = 0, "None", String.Join("+", parts.ToArray()))
    End Function

    Private Sub PixelBox_Paint(sender As Object, e As PaintEventArgs) Handles PixelBox.Paint
        Dim colorByte As Byte = Vram(&H380 + (SelectedChar >> 3))
        Dim fgIdx As Integer = (colorByte >> 4) And &HF
        Dim bgIdx As Integer = colorByte And &HF
        Dim fgCol As Color = If(fgIdx = 0, Color.Red, TmsPalette(fgIdx))
        Dim bgCol As Color = If(bgIdx = 0, Color.White, TmsPalette(bgIdx))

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
        Using bgBrush As New SolidBrush(Color.White), fgBrush As New SolidBrush(TmsPalette(&H8)), hiPen As New Pen(Color.Lime, 2)
            e.Graphics.FillRectangle(bgBrush, 0, 0, 320, 320)
            For r As Integer = 0 To 9
                For c As Integer = 0 To 9
                    Dim ch As Byte = TestLayout(r, c)
                    If ch <> &H20 Then
                        Dim patBase As Integer = &H800 + (CInt(ch) * 8)
                        For py As Integer = 0 To 7
                            Dim rowBits As Byte = Vram(patBase + py)
                            For px As Integer = 0 To 7
                                If (rowBits And (&H80 >> px)) <> 0 Then
                                    e.Graphics.FillRectangle(fgBrush, c * 32 + px * 4, r * 32 + py * 4, 4, 4)
                                End If
                            Next
                        Next
                    End If

                    ' Highlight instances of the currently selected tile in the 10x10 preview
                    If ch = SelectedChar Then
                        e.Graphics.DrawRectangle(hiPen, c * 32 + 1, r * 32 + 1, 30, 30)
                    End If
                Next
            Next
        End Using
    End Sub

    Private Sub PreviewBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PreviewBox.MouseDown
        Dim c As Integer = e.X \ 32
        Dim r As Integer = e.Y \ 32
        If c >= 0 AndAlso c < 10 AndAlso r >= 0 AndAlso r < 10 Then
            Dim clickedTile As Byte = TestLayout(r, c)
            If clickedTile <> &H20 Then
                LoadCharIntoGrid(clickedTile)
            End If
        End If
    End Sub

    Private Sub PaletteBox_Paint(sender As Object, e As PaintEventArgs) Handles PaletteBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        For idx As Integer = 0 To 255
            Dim c As Integer = idx Mod 16
            Dim r As Integer = idx \ 16
            Dim colorByte As Byte = Vram(&H380 + (idx >> 3))
            Dim fgIdx As Integer = (colorByte >> 4) And &HF
            Dim bgIdx As Integer = colorByte And &HF
            Dim fgCol As Color = If(fgIdx = 0, Color.White, TmsPalette(fgIdx))
            Dim bgCol As Color = If(bgIdx = 0, Color.White, TmsPalette(bgIdx))

            Using bgBrush As New SolidBrush(bgCol), fgBrush As New SolidBrush(fgCol)
                e.Graphics.FillRectangle(bgBrush, c * 48, r * 48, 48, 48)
                Dim patBase As Integer = &H800 + (idx * 8)
                For py As Integer = 0 To 7
                    Dim rowBits As Byte = Vram(patBase + py)
                    For px As Integer = 0 To 7
                        If (rowBits And (&H80 >> px)) <> 0 Then
                            e.Graphics.FillRectangle(fgBrush, c * 48 + px * 6, r * 48 + py * 6, 6, 6)
                        End If
                    Next
                Next
            End Using
        Next

        Using gridPen As New Pen(Color.FromArgb(55, 100, 100, 100))
            For i As Integer = 0 To 16
                e.Graphics.DrawLine(gridPen, i * 48, 0, i * 48, 768)
                e.Graphics.DrawLine(gridPen, 0, i * 48, 768, i * 48)
            Next
        End Using
        Dim selC As Integer = SelectedChar Mod 16
        Dim selR As Integer = SelectedChar \ 16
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
            SaveGridToVram()
        ElseIf e.Button = MouseButtons.Right Then
            PixelGrid(c, r) = False
            SaveGridToVram()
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
        If c >= 0 AndAlso c < 16 AndAlso r >= 0 AndAlso r < 16 Then
            LoadCharIntoGrid(CByte(r * 16 + c))
        End If
    End Sub

    Private Sub BtnCopySingle_Click(sender As Object, e As EventArgs) Handles BtnCopySingle.Click
        Dim sb As New StringBuilder()
        Dim patBase As Integer = &H800 + (CInt(SelectedChar) * 8)
        For r As Integer = 0 To 7
            sb.AppendFormat("{0:X2}", Vram(patBase + r))
            If r < 7 Then sb.Append(" ")
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied Tile >" & SelectedChar.ToString("X2") & ": " & sb.ToString(), "Tile Editor")
    End Sub

    Private Sub BtnCopyChain_Click(sender As Object, e As EventArgs) Handles BtnCopyChain.Click
        Dim sb As New StringBuilder()
        sb.AppendLine("    Public ReadOnly DCHAIN As Byte() = HexToBytes(")
        For code As Integer = &HC3 To &HCF
            sb.Append("        """)
            Dim patBase As Integer = &H800 + (code * 8)
            For r As Integer = 0 To 7
                sb.AppendFormat("{0:X2}", Vram(patBase + r))
                If r < 7 Then sb.Append(" ")
            Next
            If code < &HCF Then
                sb.AppendLine(""" &")
            Else
                sb.AppendLine(""")")
            End If
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied all 13 DCHAIN tiles (>C3..>CF) to clipboard!", "Tile Editor")
    End Sub

End Class