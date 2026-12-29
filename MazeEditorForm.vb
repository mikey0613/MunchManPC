Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Text
Imports System.Windows.Forms

Public Class MazeEditorForm
    Inherits Form

    Private EditBuffer(767) As Byte
    Private RowCount As Integer = 24
    Private VdpBaseOffset As Integer = 0

    Private LeftTile As Byte = &H20
    Private RightTile As Byte = &H20
    Private HoverCol As Integer = -1
    Private HoverRow As Integer = -1

    Private WithEvents CmbTarget As New ComboBox()
    Private WithEvents MazeBox As New PictureBox()
    Private WithEvents PaletteBox As New PictureBox()
    Private WithEvents BtnCopyHex As New Button()
    Private WithEvents BtnReset As New Button()
    Private LblStatus As New Label()

    Public Sub New()
        InitializeComponent 

        Me.Text = "Munch Man - Visual Screen & Maze Editor"
        Me.ClientSize = New Size(1200, 640)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.BackColor = Color.FromArgb(32, 32, 36)
        Me.ForeColor = Color.White

        ' 32x24 Canvas at 3x scale (768 x 576)
        MazeBox.Location = New Point(16, 16)
        MazeBox.Size = New Size(256 * 3, 192 * 3)
        MazeBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(MazeBox)

        ' Target Selector Dropdown
        CmbTarget.Location = New Point(800, 16)
        CmbTarget.Size = New Size(384, 28)
        CmbTarget.DropDownStyle = ComboBoxStyle.DropDownList
        CmbTarget.Items.AddRange(New Object() {"TITLES (32x24 Title Screen)", "SCREEN (32x22 Playfield Maze)"})
        Me.Controls.Add(CmbTarget)

        ' 16x16 Tile Palette at 3x scale (384 x 384 -> 24x24 per tile)
        PaletteBox.Location = New Point(800, 52)
        PaletteBox.Size = New Size(128 * 3, 128 * 3)
        PaletteBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PaletteBox)

        LblStatus.Location = New Point(800, 444)
        LblStatus.Size = New Size(384, 64)
        LblStatus.Font = New Font("Consolas", 9.5F)
        Me.Controls.Add(LblStatus)

        BtnCopyHex.Location = New Point(800, 514)
        BtnCopyHex.Size = New Size(384, 38)
        BtnCopyHex.BackColor = Color.FromArgb(0, 120, 215)
        BtnCopyHex.FlatStyle = FlatStyle.Flat
        BtnCopyHex.Text = "Copy HexToBytes() Code to Clipboard"
        Me.Controls.Add(BtnCopyHex)

        BtnReset.Location = New Point(800, 558)
        BtnReset.Size = New Size(384, 34)
        BtnReset.BackColor = Color.FromArgb(70, 70, 75)
        BtnReset.FlatStyle = FlatStyle.Flat
        BtnReset.Text = "Reset Changes"
        Me.Controls.Add(BtnReset)

        CmbTarget.SelectedIndex = 0
    End Sub

    Private Sub LoadSelectedTarget()
        If CmbTarget.SelectedIndex = 0 Then
            RowCount = 24
            VdpBaseOffset = 0
            Array.Copy(TITLES, EditBuffer, 768)
            MazeBox.Size = New Size(256 * 3, 192 * 3)
        Else
            RowCount = 22
            VdpBaseOffset = 64
            Array.Copy(SCREEN, EditBuffer, 704)
            MazeBox.Size = New Size(256 * 3, 176 * 3)
        End If
        UpdateStatusLabel(-1, -1)
        MazeBox.Invalidate()
        PaletteBox.Invalidate()
    End Sub

    Private Sub CmbTarget_SelectedIndexChanged(sender As Object, e As EventArgs) Handles CmbTarget.SelectedIndexChanged
        LoadSelectedTarget()
    End Sub

    Private Sub UpdateStatusLabel(c As Integer, r As Integer)
        Dim cellInfo As String = ""
        If c >= 0 AndAlso c < 32 AndAlso r >= 0 AndAlso r < RowCount Then
            cellInfo = String.Format(vbCrLf & "Cell ({0},{1}) = >{2:X2}", c, r, EditBuffer(r * 32 + c))
        End If
        LblStatus.Text = String.Format(
            "Left: >{0:X2} (Lime) | Right: >{1:X2} (Cyan)" & vbCrLf &
            "Palette: L/R-Click assign | Canvas: Mid-Click pick{2}",
            LeftTile, RightTile, cellInfo)
    End Sub

    Private Sub DrawTile(g As Graphics, charCode As Byte, destX As Integer, destY As Integer, scale As Integer)
        Dim colorByte As Byte = Vram(&H380 + (charCode >> 3))
        Dim fgIdx As Integer = (colorByte >> 4) And &HF
        Dim bgIdx As Integer = colorByte And &HF
        Dim fgCol As Color = If(fgIdx = 0, Color.White, TmsPalette(fgIdx))
        Dim bgCol As Color = If(bgIdx = 0, Color.White, TmsPalette(bgIdx))

        Using bgBrush As New SolidBrush(bgCol), fgBrush As New SolidBrush(fgCol)
            g.FillRectangle(bgBrush, destX, destY, 8 * scale, 8 * scale)
            Dim patBase As Integer = &H800 + (CInt(charCode) * 8)
            For py As Integer = 0 To 7
                Dim rowBits As Byte = Vram(patBase + py)
                For px As Integer = 0 To 7
                    If (rowBits And (&H80 >> px)) <> 0 Then
                        g.FillRectangle(fgBrush, destX + px * scale, destY + py * scale, scale, scale)
                    End If
                Next
            Next
        End Using
    End Sub

    Private Sub MazeBox_Paint(sender As Object, e As PaintEventArgs) Handles MazeBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        For r As Integer = 0 To RowCount - 1
            For c As Integer = 0 To 31
                DrawTile(e.Graphics, EditBuffer(r * 32 + c), c * 24, r * 24, 3)
            Next
        Next

        Using gridPen As New Pen(Color.FromArgb(45, 120, 120, 120))
            For c As Integer = 0 To 32
                e.Graphics.DrawLine(gridPen, c * 24, 0, c * 24, RowCount * 24)
            Next
            For r As Integer = 0 To RowCount
                e.Graphics.DrawLine(gridPen, 0, r * 24, 32 * 24, r * 24)
            Next
        End Using

        If HoverCol >= 0 AndAlso HoverCol < 32 AndAlso HoverRow >= 0 AndAlso HoverRow < RowCount Then
            Using hiPen As New Pen(Color.Red, 2)
                e.Graphics.DrawRectangle(hiPen, HoverCol * 24, HoverRow * 24, 24, 24)
            End Using
        End If
    End Sub

    Private Sub PaletteBox_Paint(sender As Object, e As PaintEventArgs) Handles PaletteBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        For idx As Integer = 0 To 255
            Dim c As Integer = idx Mod 16
            Dim r As Integer = idx \ 16
            DrawTile(e.Graphics, CByte(idx), c * 24, r * 24, 3)
        Next

        Using gridPen As New Pen(Color.FromArgb(60, 100, 100, 100))
            For i As Integer = 0 To 16
                e.Graphics.DrawLine(gridPen, i * 24, 0, i * 24, 16 * 24)
                e.Graphics.DrawLine(gridPen, 0, i * 24, 16 * 24, i * 24)
            Next
        End Using

        Dim rightC As Integer = RightTile Mod 16
        Dim rightR As Integer = RightTile \ 16
        Using rightPen As New Pen(Color.Cyan, 2)
            e.Graphics.DrawRectangle(rightPen, rightC * 24, rightR * 24, 24, 24)
        End Using

        Dim leftC As Integer = LeftTile Mod 16
        Dim leftR As Integer = LeftTile \ 16
        Using leftPen As New Pen(Color.Lime, 2)
            e.Graphics.DrawRectangle(leftPen, leftC * 24, leftR * 24, 24, 24)
        End Using
    End Sub

    Private Sub HandleMazeMouse(e As MouseEventArgs)
        Dim c As Integer = e.X \ 24
        Dim r As Integer = e.Y \ 24
        If c < 0 OrElse c >= 32 OrElse r < 0 OrElse r >= RowCount Then Return

        HoverCol = c
        HoverRow = r
        Dim idx As Integer = r * 32 + c
        Dim byteCount As Integer = RowCount * 32

        If e.Button = MouseButtons.Left Then
            EditBuffer(idx) = LeftTile
            VdpWrite(VdpBaseOffset, EditBuffer, byteCount)
        ElseIf e.Button = MouseButtons.Right Then
            EditBuffer(idx) = RightTile
            VdpWrite(VdpBaseOffset, EditBuffer, byteCount)
        ElseIf e.Button = MouseButtons.Middle Then
            LeftTile = EditBuffer(idx)
            PaletteBox.Invalidate()
        End If

        UpdateStatusLabel(c, r)
        MazeBox.Invalidate()
    End Sub

    Private Sub MazeBox_MouseDown(sender As Object, e As MouseEventArgs) Handles MazeBox.MouseDown
        HandleMazeMouse(e)
    End Sub

    Private Sub MazeBox_MouseMove(sender As Object, e As MouseEventArgs) Handles MazeBox.MouseMove
        HandleMazeMouse(e)
    End Sub

    Private Sub PaletteBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PaletteBox.MouseDown
        Dim c As Integer = e.X \ 24
        Dim r As Integer = e.Y \ 24
        If c >= 0 AndAlso c < 16 AndAlso r >= 0 AndAlso r < 16 Then
            Dim picked As Byte = CByte(r * 16 + c)
            If e.Button = MouseButtons.Left Then
                LeftTile = picked
            ElseIf e.Button = MouseButtons.Right Then
                RightTile = picked
            End If
            UpdateStatusLabel(HoverCol, HoverRow)
            PaletteBox.Invalidate()
        End If
    End Sub

    Private Sub BtnCopyHex_Click(sender As Object, e As EventArgs) Handles BtnCopyHex.Click
        Dim arrayName As String = If(CmbTarget.SelectedIndex = 0, "TITLES", "SCREEN")
        Dim sb As New StringBuilder()
        sb.AppendLine("    Public ReadOnly " & arrayName & " As Byte() = HexToBytes(")
        For r As Integer = 0 To RowCount - 1
            sb.Append("        """)
            For c As Integer = 0 To 31
                sb.AppendFormat("{0:X2}", EditBuffer(r * 32 + c))
                If c < 31 Then sb.Append(" ")
            Next
            If r < RowCount - 1 Then
                sb.AppendLine(""" &")
            Else
                sb.AppendLine(""")")
            End If
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied " & arrayName & " (" & (RowCount * 32) & " bytes) to clipboard!", "Screen Editor", MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    Private Sub BtnReset_Click(sender As Object, e As EventArgs) Handles BtnReset.Click
        LoadSelectedTarget()
        VdpWrite(VdpBaseOffset, EditBuffer, RowCount * 32)
    End Sub
End Class
