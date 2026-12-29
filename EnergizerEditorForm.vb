Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Text
Imports System.Windows.Forms

Public Class EnergizerEditorForm
    Inherits Form

    Private EditData() As Byte
    Private FrameCount As Integer = 0
    Private SelectedFrame As Integer = 0
    Private PixelGrid(7, 7) As Boolean

    Private WithEvents PixelBox As New PictureBox()
    Private WithEvents FramesBox As New PictureBox()
    Private WithEvents BtnCopySingle As New Button()
    Private WithEvents BtnCopyAll As New Button()
    Private LblInfo As New Label()
    Private LblFrames As New Label()

    Public Sub New()
        InitializeComponent()
        Me.Text = "Munch Man - TI / Texas Energizer Pixel Editor (DENG_ALL)"
        Me.ClientSize = New Size(820, 480)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.BackColor = Color.FromArgb(32, 32, 36)
        Me.ForeColor = Color.White

        ' Clone DENG_ALL so edits can be previewed and exported cleanly
        ReDim EditData(DENG_ALL.Length - 1)
        Array.Copy(DENG_ALL, EditData, DENG_ALL.Length)
        FrameCount = EditData.Length \ 8

        ' Enlarged 8x8 Pixel Grid (320 x 320 -> 40x40 per pixel)
        PixelBox.Location = New Point(16, 16)
        PixelBox.Size = New Size(320, 320)
        PixelBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(PixelBox)

        LblFrames.Location = New Point(356, 16)
        LblFrames.Size = New Size(440, 22)
        LblFrames.Font = New Font("Consolas", 9.5F)
        LblFrames.Text = "DENG_ALL Frames (Click any frame to edit):"
        Me.Controls.Add(LblFrames)

        ' Gallery of all DENG_ALL frames (8 columns x N rows at 48x48 per tile)
        Dim rowsNeeded As Integer = Math.Max(1, (FrameCount + 7) \ 8)
        FramesBox.Location = New Point(356, 44)
        FramesBox.Size = New Size(8 * 54, rowsNeeded * 54)
        FramesBox.BorderStyle = BorderStyle.FixedSingle
        Me.Controls.Add(FramesBox)

        LblInfo.Location = New Point(16, 346)
        LblInfo.Size = New Size(320, 46)
        LblInfo.Font = New Font("Consolas", 9.5F)
        Me.Controls.Add(LblInfo)

        BtnCopySingle.Location = New Point(16, 400)
        BtnCopySingle.Size = New Size(155, 36)
        BtnCopySingle.BackColor = Color.FromArgb(70, 70, 75)
        BtnCopySingle.FlatStyle = FlatStyle.Flat
        BtnCopySingle.Text = "Copy 1 Frame Hex"
        Me.Controls.Add(BtnCopySingle)

        BtnCopyAll.Location = New Point(181, 400)
        BtnCopyAll.Size = New Size(155, 36)
        BtnCopyAll.BackColor = Color.FromArgb(0, 120, 215)
        BtnCopyAll.FlatStyle = FlatStyle.Flat
        BtnCopyAll.Text = "Copy DENG_ALL"
        Me.Controls.Add(BtnCopyAll)

        LoadFrameIntoGrid(0)
    End Sub

    Private Sub LoadFrameIntoGrid(frameIdx As Integer)
        If frameIdx < 0 OrElse frameIdx >= FrameCount Then Return
        SelectedFrame = frameIdx
        Dim baseOffset As Integer = frameIdx * 8
        For r As Integer = 0 To 7
            Dim rowBits As Byte = EditData(baseOffset + r)
            For c As Integer = 0 To 7
                PixelGrid(c, r) = ((rowBits And (&H80 >> c)) <> 0)
            Next
        Next
        UpdateInfoLabel()
        PixelBox.Invalidate()
        FramesBox.Invalidate()
    End Sub

    Private Sub SaveGridToFrame()
        Dim baseOffset As Integer = SelectedFrame * 8
        For r As Integer = 0 To 7
            Dim rowBits As Byte = 0
            For c As Integer = 0 To 7
                If PixelGrid(c, r) Then
                    rowBits = rowBits Or CByte(&H80 >> c)
                End If
            Next
            EditData(baseOffset + r) = rowBits
            ' Also live-update >6C (&HB60) in VRAM so the main game window previews it immediately
            Vram(&HB60 + r) = rowBits
        Next
        UpdateInfoLabel()
        PixelBox.Invalidate()
        FramesBox.Invalidate()
    End Sub

    Private Sub UpdateInfoLabel()
        Dim sb As New StringBuilder()
        Dim baseOffset As Integer = SelectedFrame * 8
        For r As Integer = 0 To 7
            sb.AppendFormat("{0:X2}", EditData(baseOffset + r))
            If r < 7 Then sb.Append(" ")
        Next
        LblInfo.Text = String.Format("Frame {0} (Offset +{1}): {2}" & vbCrLf & "Left-Click: Set | Right-Click: Clear",
                                     SelectedFrame, baseOffset, sb.ToString())
    End Sub

    Private Sub PixelBox_Paint(sender As Object, e As PaintEventArgs) Handles PixelBox.Paint
        Using fgBrush As New SolidBrush(TmsPalette(&H3)), bgBrush As New SolidBrush(Color.White), gridPen As New Pen(Color.FromArgb(90, 128, 128, 128))
            For r As Integer = 0 To 7
                For c As Integer = 0 To 7
                    e.Graphics.FillRectangle(If(PixelGrid(c, r), fgBrush, bgBrush), c * 40, r * 40, 40, 40)
                    e.Graphics.DrawRectangle(gridPen, c * 40, r * 40, 40, 40)
                Next
            Next
        End Using
    End Sub

    Private Sub FramesBox_Paint(sender As Object, e As PaintEventArgs) Handles FramesBox.Paint
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor
        Using bgBrush As New SolidBrush(Color.White), greenBrush As New SolidBrush(TmsPalette(&H3)), selPen As New Pen(Color.Lime, 3)
            e.Graphics.FillRectangle(bgBrush, 0, 0, FramesBox.Width, FramesBox.Height)
            For idx As Integer = 0 To FrameCount - 1
                Dim c As Integer = idx Mod 8
                Dim r As Integer = idx \ 8
                Dim destX As Integer = c * 54 + 3
                Dim destY As Integer = r * 54 + 3
                Dim baseOffset As Integer = idx * 8

                For py As Integer = 0 To 7
                    Dim rowBits As Byte = EditData(baseOffset + py)
                    For px As Integer = 0 To 7
                        If (rowBits And (&H80 >> px)) <> 0 Then
                            e.Graphics.FillRectangle(greenBrush, destX + px * 6, destY + py * 6, 6, 6)
                        End If
                    Next
                Next

                If idx = SelectedFrame Then
                    e.Graphics.DrawRectangle(selPen, c * 54 + 1, r * 54 + 1, 51, 51)
                End If
            Next
        End Using
    End Sub

    Private Sub HandlePixelMouse(e As MouseEventArgs)
        Dim c As Integer = e.X \ 40
        Dim r As Integer = e.Y \ 40
        If c < 0 OrElse c > 7 OrElse r < 0 OrElse r > 7 Then Return

        If e.Button = MouseButtons.Left Then
            PixelGrid(c, r) = True
            SaveGridToFrame()
        ElseIf e.Button = MouseButtons.Right Then
            PixelGrid(c, r) = False
            SaveGridToFrame()
        End If
    End Sub

    Private Sub PixelBox_MouseDown(sender As Object, e As MouseEventArgs) Handles PixelBox.MouseDown
        HandlePixelMouse(e)
    End Sub

    Private Sub PixelBox_MouseMove(sender As Object, e As MouseEventArgs) Handles PixelBox.MouseMove
        HandlePixelMouse(e)
    End Sub

    Private Sub FramesBox_MouseDown(sender As Object, e As MouseEventArgs) Handles FramesBox.MouseDown
        Dim c As Integer = e.X \ 54
        Dim r As Integer = e.Y \ 54
        Dim idx As Integer = r * 8 + c
        If c >= 0 AndAlso c < 8 AndAlso idx >= 0 AndAlso idx < FrameCount Then
            LoadFrameIntoGrid(idx)
        End If
    End Sub

    Private Sub BtnCopySingle_Click(sender As Object, e As EventArgs) Handles BtnCopySingle.Click
        Dim sb As New StringBuilder()
        Dim baseOffset As Integer = SelectedFrame * 8
        For r As Integer = 0 To 7
            sb.AppendFormat("{0:X2}", EditData(baseOffset + r))
            If r < 7 Then sb.Append(" ")
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied Frame " & SelectedFrame & ": " & sb.ToString(), "Energizer Editor")
    End Sub

    Private Sub BtnCopyAll_Click(sender As Object, e As EventArgs) Handles BtnCopyAll.Click
        Dim sb As New StringBuilder()
        sb.AppendLine("    Public ReadOnly DENG_ALL As Byte() = HexToBytes(")
        For idx As Integer = 0 To FrameCount - 1
            sb.Append("        """)
            Dim baseOffset As Integer = idx * 8
            For r As Integer = 0 To 7
                sb.AppendFormat("{0:X2}", EditData(baseOffset + r))
                If r < 7 Then sb.Append(" ")
            Next
            If idx < FrameCount - 1 Then
                sb.AppendLine(""" &")
            Else
                sb.AppendLine(""")")
            End If
        Next
        Clipboard.SetText(sb.ToString())
        MessageBox.Show("Copied entire DENG_ALL (" & EditData.Length & " bytes) to clipboard!", "Energizer Editor")
    End Sub
End Class
