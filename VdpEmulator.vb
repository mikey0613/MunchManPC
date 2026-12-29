Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.Runtime.InteropServices

Public Module VdpEmulator

    ' 16 KB TI-99/4A Video RAM
    Public ReadOnly Vram(16383) As Byte

    ' VDP Register 7: High nibble = Text FG, Low nibble = Screen Backdrop Color
    Public VdpReg7 As Byte = &H17

    ' Standard 6x8 TI-99/4A GROM ASCII Font (Chars >20 to >5F) so text renders immediately
    ' without needing a separate GROM dump file.
    Private ReadOnly GromFont5x7 As New Dictionary(Of Char, Byte()) From {
        {" "c, {&H0, &H0, &H0, &H0, &H0, &H0, &H0, &H0}},
        {"!"c, {&H10, &H10, &H10, &H10, &H10, &H0, &H10, &H0}},
        {"#"c, {&H28, &H28, &H7C, &H28, &H7C, &H28, &H28, &H0}},
        {"("c, {&H10, &H20, &H40, &H40, &H40, &H20, &H10, &H0}},
        {")"c, {&H10, &H8, &H4, &H4, &H4, &H8, &H10, &H0}},
        {"*"c, {&H0, &H28, &H10, &H7C, &H10, &H28, &H0, &H0}},
        {"-"c, {&H0, &H0, &H0, &H7C, &H0, &H0, &H0, &H0}},
        {"."c, {&H0, &H0, &H0, &H0, &H0, &H18, &H18, &H0}},
        {"0"c, {&H38, &H44, &H4C, &H54, &H64, &H44, &H38, &H0}},
        {"1"c, {&H10, &H30, &H10, &H10, &H10, &H10, &H38, &H0}},
        {"2"c, {&H38, &H44, &H4, &H8, &H10, &H20, &H7C, &H0}},
        {"3"c, {&H7C, &H8, &H10, &H8, &H4, &H44, &H38, &H0}},
        {"4"c, {&H8, &H18, &H28, &H48, &H7C, &H8, &H8, &H0}},
        {"5"c, {&H7C, &H40, &H78, &H4, &H4, &H44, &H38, &H0}},
        {"6"c, {&H18, &H20, &H40, &H78, &H44, &H44, &H38, &H0}},
        {"7"c, {&H7C, &H4, &H8, &H10, &H20, &H20, &H20, &H0}},
        {"8"c, {&H38, &H44, &H44, &H38, &H44, &H44, &H38, &H0}},
        {"9"c, {&H38, &H44, &H44, &H3C, &H4, &H8, &H30, &H0}},
        {"?"c, {&H38, &H44, &H4, &H8, &H10, &H0, &H10, &H0}},
        {"@"c, {&H38, &H44, &H5C, &H54, &H5C, &H40, &H38, &H0}},
        {"A"c, {&H38, &H44, &H44, &H7C, &H44, &H44, &H44, &H0}},
        {"B"c, {&H78, &H44, &H44, &H78, &H44, &H44, &H78, &H0}},
        {"C"c, {&H38, &H44, &H40, &H40, &H40, &H44, &H38, &H0}},
        {"D"c, {&H70, &H48, &H44, &H44, &H44, &H48, &H70, &H0}},
        {"E"c, {&H7C, &H40, &H40, &H78, &H40, &H40, &H7C, &H0}},
        {"F"c, {&H7C, &H40, &H40, &H78, &H40, &H40, &H40, &H0}},
        {"G"c, {&H38, &H44, &H40, &H5C, &H44, &H44, &H3C, &H0}},
        {"H"c, {&H44, &H44, &H44, &H7C, &H44, &H44, &H44, &H0}},
        {"I"c, {&H38, &H10, &H10, &H10, &H10, &H10, &H38, &H0}},
        {"J"c, {&H1C, &H8, &H8, &H8, &H8, &H48, &H30, &H0}},
        {"K"c, {&H44, &H48, &H50, &H60, &H50, &H48, &H44, &H0}},
        {"L"c, {&H40, &H40, &H40, &H40, &H40, &H40, &H7C, &H0}},
        {"M"c, {&H44, &H6C, &H54, &H54, &H44, &H44, &H44, &H0}},
        {"N"c, {&H44, &H44, &H64, &H54, &H4C, &H44, &H44, &H0}},
        {"O"c, {&H38, &H44, &H44, &H44, &H44, &H44, &H38, &H0}},
        {"P"c, {&H78, &H44, &H44, &H78, &H40, &H40, &H40, &H0}},
        {"Q"c, {&H38, &H44, &H44, &H44, &H54, &H48, &H34, &H0}},
        {"R"c, {&H78, &H44, &H44, &H78, &H50, &H48, &H44, &H0}},
        {"S"c, {&H38, &H44, &H40, &H38, &H4, &H44, &H38, &H0}},
        {"T"c, {&H7C, &H10, &H10, &H10, &H10, &H10, &H10, &H0}},
        {"U"c, {&H44, &H44, &H44, &H44, &H44, &H44, &H38, &H0}},
        {"V"c, {&H44, &H44, &H44, &H44, &H44, &H28, &H10, &H0}},
        {"W"c, {&H44, &H44, &H44, &H54, &H54, &H6C, &H44, &H0}},
        {"X"c, {&H44, &H44, &H28, &H10, &H28, &H44, &H44, &H0}},
        {"Y"c, {&H44, &H44, &H28, &H10, &H10, &H10, &H10, &H0}},
        {"Z"c, {&H7C, &H4, &H8, &H10, &H20, &H40, &H7C, &H0}}
    }

    ' =========================================================================
    ' 1. VDP MEMORY ACCESS HELPERS (Matches @WRITE and @READ in MUNCHRAM)
    ' =========================================================================
    Public Sub VdpWrite(vdpAddress As Integer, data As Byte(), Optional count As Integer = -1)
        Dim len As Integer = If(count < 0, data.Length, Math.Min(count, data.Length))
        Array.Copy(data, 0, Vram, vdpAddress And &H3FFF, len)
    End Sub

    Public Sub VdpWriteByte(vdpAddress As Integer, value As Byte)
        Vram(vdpAddress And &H3FFF) = value
    End Sub

    Public Sub VdpFill(vdpAddress As Integer, value As Byte, count As Integer)
        For i As Integer = 0 To count - 1
            Vram((vdpAddress + i) And &H3FFF) = value
        Next
    End Sub

    Public Function VdpReadByte(vdpAddress As Integer) As Byte
        Return Vram(vdpAddress And &H3FFF)
    End Function

    ' =========================================================================
    ' 2. INITIALIZE VDP VRAM TABLES (Mirrors Pages 17-20 of MUNCHRAM)
    ' =========================================================================
    ' =========================================================================
    ' 2. INITIALIZE VDP VRAM TABLES (Mirrors Pages 17-20 of MUNCHRAM)
    ' =========================================================================
    Public Sub InitializeMunchVdp()
        Array.Clear(Vram, 0, Vram.Length)

        ' Load ASCII GROM font patterns (>20..>5F) into VDP >0900..>0AFF (&H800 + ascii * 8)
        For Each kvp In GromFont5x7
            Dim asciiCode As Integer = AscW(kvp.Key)
            Dim addr As Integer = &H800 + (asciiCode * 8)
            Array.Copy(kvp.Value, 0, Vram, addr, 8)
        Next

        ' Copyright symbol at >0A00 (Char >40)
        VdpWrite(&HA00, HexToBytes("3C 42 99 A1 A1 99 42 3C"))

        ' Chars >28, >29, >2D copied to >5D, >5E, >5F (Page 18: "(", ")", "-")
        Array.Copy(Vram, &H940, Vram, &HAE8, 8)
        Array.Copy(Vram, &H948, Vram, &HAF0, 8)
        Array.Copy(Vram, &H968, Vram, &HAF8, 8)

        ' Maze walls, corners, door, Munch-Man life icon, splats, logo, digits
        VdpWrite(&H800, DMAZE, 256)
        VdpWrite(&H908, DNEWCH, 56)
        VdpWrite(&HAD8, DEXPL, 8)
        VdpWrite(&HBA0, DPC2RT, 8)
        VdpWrite(&H600, DSPLAT, 88)
        VdpWrite(&H940, DLOGO, 64)
        VdpWrite(&HF00, DNUM_ALL, 48)

        ' Load original TI-99/4A DCHAIN patterns (>C3..>CF -> &HE18..&HE7F, 104 bytes)
        VdpWrite(&HE18, DCHAIN, 104)

        ' Map 1-sided horizontal (>C1, >C2) to >C3 (&HE18) and 1-sided vertical (>C4, >C8) to >CC (&HE60)
        Dim horizChain(7) As Byte
        Dim vertChain(7) As Byte
        Array.Copy(Vram, &HE18, horizChain, 0, 8) ' >C3
        Array.Copy(Vram, &HE60, vertChain, 0, 8)  ' >CC

        VdpWrite(&HE08, horizChain, 8) ' >C1
        VdpWrite(&HE10, horizChain, 8) ' >C2
        VdpWrite(&HE20, vertChain, 8)  ' >C4
        VdpWrite(&HE40, vertChain, 8)  ' >C8

        ' Dot/Blank placeholders (>0E98..>0EF8)
        For addr As Integer = &HE98 To &HEF8 Step 8
            VdpWrite(addr, DDOTS, 8)
        Next

        ' Green & Blue score border arrows (>0BA8, >0CA8)
        VdpWrite(&HBA8, DARRLT, 8)
        VdpWrite(&HBB0, DARRRT, 8)
        VdpWrite(&HCA8, DARRLT, 8)
        VdpWrite(&HCB0, DARRRT, 8)

        ' Default Hoonos sprites (>0B00..>0FC0) & Munch-Man "P" (>0B80)
        VdpWrite(&HB00, DMON_ALL, 64)
        VdpWrite(&HB80, DPC2RT, 24)

        ' Dark Red score borders (>0D80 = >B0, >0DA0..>0DBF = >B4..>B7)
        VdpWrite(&HD80, DBORD_ALL, 8)
        Dim restBord(31) As Byte
        Array.Copy(DBORD_ALL, 8, restBord, 0, 32)
        VdpWrite(&HDA0, restBord, 32)

        ' Hoonos pen walls (>B1 = &HD88, >B2 = &HD90, >B3 = &HD98 matching tile >04)
        VdpWrite(&HD88, HexToBytes("0E 0E 0E 0E 0E 0E 0E 0E"), 8) ' >B1: Thick right 3D wall
        VdpWrite(&HD90, HexToBytes("40 40 40 40 40 40 40 40"), 8) ' >B2: Thin left wall
        VdpWrite(&HD98, HexToBytes("00 FF FF FF 00 00 00 00"), 8) ' >B3: Single bottom bar matching >04

        ' Initialize Pattern Color Table (>0380..>039F) per Page 20
        VdpWriteByte(&H385, &H6F)
        VdpFill(&H380, &H1F, 13)
        VdpFill(&H38D, &H3F, 9)
        VdpFill(&H396, &H1F, 4)
        VdpFill(&H39A, &H5F, 3)
        VdpWriteByte(&H390, &H1F)
        VdpWriteByte(&H392, &H4F)
        VdpWriteByte(&H394, &H8F)
        VdpWriteByte(&H38C, &HAF)
        VdpWrite(&H39E, HexToBytes("4F 1F"), 2)
    End Sub

    ' =========================================================================
    ' 3. FAST 256x192 FRAME RENDERER (Reads Screen, Colors, and Sprites from Vram)
    '    Call this inside RenderGameFrame(VirtualGfx) on your 256x192 Bitmap.
    ' =========================================================================
    Public Sub RenderVdpFrame(targetBmp As Bitmap)
        Dim rect As New Rectangle(0, 0, 256, 192)
        Dim bmpData As BitmapData = targetBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb)
        Dim pixels(256 * 192 - 1) As Integer

        ' 1. Fill backdrop color from VDP Register 7 (low nibble)
        Dim backdropColor As Integer = TmsPalette(VdpReg7 And &HF).ToArgb()
        If (VdpReg7 And &HF) = 0 Then backdropColor = Color.Black.ToArgb()
        For i As Integer = 0 To pixels.Length - 1
            pixels(i) = backdropColor
        Next

        ' 2. Render 32x24 Background Tiles (Screen Image Table at >0000)
        For tileRow As Integer = 0 To 23
            For tileCol As Integer = 0 To 31
                Dim charCode As Integer = Vram(tileRow * 32 + tileCol)
                Dim colorByte As Byte = Vram(&H380 + (charCode >> 3))
                Dim fgIdx As Integer = (colorByte >> 4) And &HF
                Dim bgIdx As Integer = colorByte And &HF

                Dim fgArgb As Integer = If(fgIdx = 0, backdropColor, TmsPalette(fgIdx).ToArgb())
                Dim bgArgb As Integer = If(bgIdx = 0, backdropColor, TmsPalette(bgIdx).ToArgb())

                Dim charPatBase As Integer = &H800 + (charCode * 8)
                Dim baseX As Integer = tileCol * 8
                Dim baseY As Integer = tileRow * 8

                For py As Integer = 0 To 7
                    Dim rowBits As Byte = Vram(charPatBase + py)
                    Dim destOffset As Integer = (baseY + py) * 256 + baseX
                    For px As Integer = 0 To 7
                        Dim bitSet As Boolean = (rowBits And (&H80 >> px)) <> 0
                        pixels(destOffset + px) = If(bitSet, fgArgb, bgArgb)
                    Next
                Next
            Next
        Next

                ' 3. Render up to 32 Hardware Sprites (8x8 per VDP Reg 1 = >A0, Sprite Attribute Table at >0300)
        Dim activeSprites As Integer = 0
        For s As Integer = 0 To 31
            If Vram(&H300 + s * 4) = &HD0 Then Exit For
            activeSprites += 1
        Next

        For s As Integer = activeSprites - 1 To 0 Step -1
            Dim satAddr As Integer = &H300 + s * 4
            Dim rawY As Integer = Vram(satAddr)
            Dim rawX As Integer = Vram(satAddr + 1)
            Dim patCode As Integer = Vram(satAddr + 2)
            Dim colorByte As Byte = Vram(satAddr + 3)

            Dim colIdx As Integer = colorByte And &HF
            If colIdx = 0 Then Continue For

            Dim screenY As Integer = If(rawY >= &HE0, rawY - 256, rawY) + 1
            Dim screenX As Integer = If((colorByte And &H80) <> 0, rawX - 32, rawX)
            Dim spriteArgb As Integer = TmsPalette(colIdx).ToArgb()

            ' VDP Reg 1 = >A0 -> 8x8 sprites; Sprite Pattern Table starts at >0000 (VDP Reg 6 = 0)
            Dim spritePatBase As Integer = patCode * 8

            For py As Integer = 0 To 7
                Dim destY As Integer = screenY + py
                If destY < 0 OrElse destY >= 192 Then Continue For

                Dim rowBits As Byte = Vram(spritePatBase + py)
                For px As Integer = 0 To 7
                    If (rowBits And (&H80 >> px)) <> 0 Then
                        Dim destX As Integer = screenX + px
                        If destX >= 0 AndAlso destX < 256 Then
                            pixels(destY * 256 + destX) = spriteArgb
                        End If
                    End If
                Next
            Next
        Next

        Marshal.Copy(pixels, 0, bmpData.Scan0, pixels.Length)
        targetBmp.UnlockBits(bmpData)
    End Sub


End Module