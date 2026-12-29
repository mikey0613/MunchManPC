Imports System.Drawing
Imports System.Drawing.Imaging

Public Module VdpGraphics

    ' Official TMS9918A 16-Color Palette (Indices 0 to 15):
    '  0: Transparent,  1: Black,      2: Med Green,  3: Light Green   4: Dark Blue,    5: Light Blue, 6: Dark Red,   7: Cyan
    '  8: Med Red,      9: Light Red, 10: Dark Yel,  11: Light Yellow 12: Dark Green,  13: Magenta,   14: Gray,      15: White
    Public ReadOnly TmsPalette As Color() = {
        Color.Transparent,
        Color.FromArgb(255, 0, 0, 0),
        Color.FromArgb(255, 33, 200, 66),
        Color.FromArgb(255, 94, 220, 120),
        Color.FromArgb(255, 84, 85, 237),
        Color.FromArgb(255, 125, 118, 252),
        Color.FromArgb(255, 212, 82, 77),
        Color.FromArgb(255, 66, 235, 245),
        Color.FromArgb(255, 252, 85, 84),
        Color.FromArgb(255, 255, 121, 120),
        Color.FromArgb(255, 212, 193, 84),
        Color.FromArgb(255, 230, 206, 128),
        Color.FromArgb(255, 33, 176, 59),
        Color.FromArgb(255, 201, 91, 186),
        Color.FromArgb(255, 204, 204, 204),
        Color.FromArgb(255, 255, 255, 255)
    }

    ''' <summary>
    ''' Converts a 16-character hex string (8 bytes) into an 8x8 background tile Bitmap.
    ''' </summary>
    Public Function DecodeChar8x8(hexPattern As String, fgColorIndex As Integer, Optional bgColorIndex As Integer = 0) As Bitmap
        Dim cleanHex As String = hexPattern.Replace(" ", "").Replace(">", "").Trim()
        If cleanHex.Length < 16 Then Throw New ArgumentException("8x8 character requires 16 hex digits (8 bytes).")

        Dim bmp As New Bitmap(8, 8, PixelFormat.Format32bppPArgb)
        Dim fg As Color = TmsPalette(fgColorIndex And &HF)
        Dim bg As Color = TmsPalette(bgColorIndex And &HF)

        For row As Integer = 0 To 7
            Dim rowByte As Byte = Convert.ToByte(cleanHex.Substring(row * 2, 2), 16)
            For col As Integer = 0 To 7
                Dim bitSet As Boolean = (rowByte And (&H80 >> col)) <> 0
                bmp.SetPixel(col, row, If(bitSet, fg, bg))
            Next
        Next

        Return bmp
    End Function

    ''' <summary>
    ''' Converts a 64-character hex string (32 bytes) into a 16x16 TI-99/4A hardware sprite Bitmap.
    ''' Follows TMS9918A 4-quadrant layout: Top-Left, Bottom-Left, Top-Right, Bottom-Right.
    ''' </summary>
    Public Function DecodeSprite16x16(hexPattern As String, spriteColorIndex As Integer) As Bitmap
        Dim cleanHex As String = hexPattern.Replace(" ", "").Replace(">", "").Trim()
        If cleanHex.Length < 64 Then Throw New ArgumentException("16x16 sprite requires 64 hex digits (32 bytes).")

        Dim bmp As New Bitmap(16, 16, PixelFormat.Format32bppPArgb)
        Dim fg As Color = TmsPalette(spriteColorIndex And &HF)

        ' Quadrant offsets in pixels: (0,0), (0,8), (8,0), (8,8)
        Dim quadX As Integer() = {0, 0, 8, 8}
        Dim quadY As Integer() = {0, 8, 0, 8}

        For quad As Integer = 0 To 3
            Dim byteOffset As Integer = quad * 8
            For row As Integer = 0 To 7
                Dim rowByte As Byte = Convert.ToByte(cleanHex.Substring((byteOffset + row) * 2, 2), 16)
                For col As Integer = 0 To 7
                    If (rowByte And (&H80 >> col)) <> 0 Then
                        bmp.SetPixel(quadX(quad) + col, quadY(quad) + row, fg)
                    Else
                        bmp.SetPixel(quadX(quad) + col, quadY(quad) + row, Color.Transparent)
                    End If
                Next
            Next
        Next

        Return bmp
    End Function

End Module
