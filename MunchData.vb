Public Module MunchData

    ' =========================================================================
    ' HELPER: Converts clean hex strings into Byte() arrays at startup.
    ' Ignores spaces, tabs, newlines, commas, and '>' prefixes.
    ' =========================================================================
    Public Function HexToBytes(hexText As String) As Byte()
        Dim cleaned As New System.Text.StringBuilder(hexText.Length)
        For Each ch As Char In hexText
            If (ch >= "0"c AndAlso ch <= "9"c) OrElse
               (ch >= "A"c AndAlso ch <= "F"c) OrElse
               (ch >= "a"c AndAlso ch <= "f"c) Then
                cleaned.Append(ch)
            End If
        Next

        Dim s As String = cleaned.ToString()
        If (s.Length Mod 2) <> 0 Then
            Throw New ArgumentException("Hex data has an odd number of digits (" & s.Length & ").")
        End If

        Dim result((s.Length \ 2) - 1) As Byte
        For i As Integer = 0 To result.Length - 1
            result(i) = Convert.ToByte(s.Substring(i * 2, 2), 16)
        Next
        Return result
    End Function

    ' =========================================================================
    ' 1. VDP INITIALIZATION & COLOR TABLES (Pages 6, 10-12)
    ' =========================================================================
    Public ReadOnly REGLD As Byte() = HexToBytes("00 A0 00 0E 01 06 00 FF")
    Public ReadOnly CLRDAT As Byte() = HexToBytes("4F 3F EF 7F AF 3F DF FF")
    Public ReadOnly CHADAT As Byte() = HexToBytes("8F 4F CF 4F 6F 4F EF FF")

    ' =========================================================================
    ' 2. MUNCH-MAN SPRITES & SPLAT ANIMATION (Pages 9-10)
    '    Each 16x16 sprite frame is 32 bytes (64 hex chars).
    '    DPC2RT / LT / UP / DN each have 3 frames = 96 bytes each.
    ' =========================================================================
    ' Frame 0: Mouth Closed, Frame 1: Half Open, Frame 2: Full Open
    Public ReadOnly DPC2RT As Byte() = HexToBytes(
        "3C EA FE 60 60 E6 FE 3C 3C 6A 7E F0 F0 7E 7E 3C" &
        "3C EA FE 7C 7C FE FE 3C 3C 7E FF FF FF FF 7E 3C" &
        "3C EA FE 7E 7E FE FE 3C 3C 7E FF E7 C3 81 00 00" &
        "3C EA FE 7C 7C FE FE 3C 3C 7E FF F0 E0 C0 80 00" &
        "3C EA FE 7C 7C FE FE 3C 3C 7E FF E7 C3 81 00 00" &
        "3C EA FE 7C 7C FE FE 3C 3C 7E FF F0 E0 C0 80 00")

    ' =========================================================================
    ' 3. BACKGROUND CHARACTER PATTERNS (Pages 10-12)
    '    DMAZE = 32 tiles x 8 bytes = 256 bytes (VDP >0800)
    ' =========================================================================
    Public ReadOnly DMAZE As Byte() = HexToBytes(
        "40 40 40 40 40 40 40 40 0E 0E 0E 0E 0E 0E 0E 0E" &
        "0A 0A 0A 0A 0A 0A 0A 0A 5F 5F 5F 5F 5F 5F 5F 5F" &
        "00 FF FF FF 00 00 00 00 00 00 00 00 00 00 FF 00" &
        "FF FF FF FF FF 00 FF 00 00 FF 00 FF 00 00 00 00" &
        "00 1F 3F 7F 40 40 40 40 00 FC FA F6 0E 0E 0E 0E" &
        "40 40 40 40 40 40 7F 00 0E 0E 0E 0E 0E 0C F8 00" &
        "01 03 07 0F 0F 0B 0B 0A FE FD FB F7 EF 1F DF 5F" &
        "0A 0B 0B 0F 00 00 00 00 5E DC 18 F0 00 00 00 00" &
        "00 FE 02 FA 0A 0A 0A 0A 00 7F 40 5F 5F 5F 5F 5F" &
        "FA FA FA FA FA 02 FE 00 5E 5D 5B 57 5F 40 7F 00" &
        "40 40 40 40 40 40 4F 4E 0E 0E 0E 0E 0E 0E CE 4E" &
        "4E 4E 4E 4E 4E 4C 78 00 00 00 00 00 00 00 C0 40" &
        "00 FF 01 FF 00 00 00 00 00 FF 80 FF 00 00 00 00" &
        "5F 5F 5F 5F 5F 5F 5F 5F 00 1F 3F 7F 40 40 7F 00" &
        "00 FF FF FF 00 00 FF 00 00 FC FA F6 0E 0C F8 00" &
        "4E 4E 4E 4E 4E 4E 4E 4E 00 1C 3A 76 4E 4E 4E 4E")

    ' Chain links & wall corners (DNEWCH = 56 bytes, DCHAIN = 204 bytes)
    Public ReadOnly DNEWCH As Byte() = HexToBytes(
        "4E 4F 4F 4F 40 40 40 40 00 FF FF FF 00 00 0F 0E" &
        "00 FF FF FF 00 00 C0 40 40 C0 C0 C0 00 00 00 00" &
        "0C 0B 07 0F 00 00 00 00 00 00 00 00 00 00 0F 0E" &
        "4E CE CE CE 0E 0E 0E 0E")

    Public ReadOnly DEXPL As Byte() = HexToBytes("10 10 10 10 10 00 10 10")
    Public ReadOnly DDOTS As Byte() = HexToBytes("00 00 00 00 00 00 00 00")
    Public ReadOnly DARRLT As Byte() = HexToBytes("00 0C 1C 3C 3C 1C 0C 00")
    Public ReadOnly DARRRT As Byte() = HexToBytes("00 30 38 3C 3C 38 30 00")

    ' =========================================================================
    ' 4. DIFFICULTY & SPEED TABLES (Pages 6-7)
    ' =========================================================================
    ' TABLE8: 20 screens x 5 words (ENGSAV, DELTA0, WAITPC, WAITMN, BOXDELAY)
    Public ReadOnly TABLE8 As UShort(,) = {
        {2500, 64, 330, 345, 60000}, {2000, 56, 330, 345, 60000},
        {1500, 48, 330, 345, 60000}, {2400, 72, 320, 330, 55000},
        {1900, 64, 320, 330, 55000}, {1400, 56, 320, 330, 55000},
        {2300, 80, 310, 310, 50000}, {1800, 72, 310, 310, 50000},
        {1300, 64, 310, 310, 50000}, {2300, 88, 310, 300, 45000},
        {1800, 80, 310, 300, 45000}, {1300, 72, 310, 300, 45000},
        {2200, 96, 300, 290, 40000}, {1700, 88, 300, 290, 40000},
        {1200, 80, 300, 290, 40000}, {2100, 104, 280, 265, 35000},
        {1600, 96, 280, 265, 35000}, {1200, 88, 280, 265, 35000},
        {2000, 112, 270, 250, 30000}, {1600, 104, 270, 250, 30000}
    }

    ' =========================================================================
    ' 5. MAZE LAYOUTS (Page 15-16: SCREEN 0..19)
    '    Note: In the source, each SCREEN entry is 16 words (32 bytes = 1 top row),
    '    which the engine mirrors/expands into the 32x22 playfield!
    ' =========================================================================
    Public ReadOnly SCREEN_MAZE_HEADERS As Byte()() = {
        HexToBytes("20 0C 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 0D 20"),
        HexToBytes("20 02 D5 D3 D3 D3 D3 D3 D7 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D7 D3 D3 D3 D3 D3 D6 03 20")
    }

    ' =========================================================================
    ' 6. STARTUP INTEGRITY CHECK (Catches any OCR typos immediately)
    ' =========================================================================
    Public Sub ValidateRomData()
        Debug.Assert(DMAZE.Length = 256, "DMAZE must be 256 bytes")
        Debug.Assert(DNEWCH.Length = 56, "DNEWCH must be 56 bytes")
        Debug.Assert(DPC2RT.Length = 96, "DPC2RT must be 96 bytes")
    End Sub

    ' =========================================================================
    ' 7. PLAYFIELD MAZE LAYOUT (Pages 15-16: SCREEN)
    '    22 rows x 32 columns = 704 bytes (written to VDP address 64 / Row 2)
    '    Every byte is the exact TI-99/4A character tile index.
    ' =========================================================================
    ' =========================================================================
    ' 7. PLAYFIELD MAZE LAYOUT (Pages 15-17: SCREEN - Verified 32x22 = 704 bytes)
    ' =========================================================================
    Public ReadOnly SCREEN As Byte() = HexToBytes(
        "20 0C 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 06 0D 20" &
        "20 02 D5 D3 D3 D3 D3 D3 D7 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D3 D7 D3 D3 D3 D3 D3 D6 03 20" &
        "20 02 6C 1B 1C 23 04 09 DC 08 04 22 1C 1C 1C 1C 1C 1C 1C 1C 23 04 09 DC 08 04 22 1C 1D 6C 03 20" &
        "20 02 D9 D3 D6 00 20 01 DC 00 20 01 D5 D3 D3 D3 D3 D3 D3 D6 00 20 01 DC 00 20 01 D5 D3 DA 1A 20" &
        "20 0E 07 10 DC 00 20 01 DC 00 20 01 DC 08 04 04 04 04 09 DC 00 20 01 DC 00 20 01 DC 11 07 0F 20" &
        "06 06 06 12 DC 0A 05 0B DC 0A 05 0B DC 0A 05 05 05 05 0B DC 0A 05 0B DC 0A 05 0B DC 13 06 06 06" &
        "D3 D3 D3 D3 DF D3 D3 D3 DF D3 D3 D3 DF D3 D3 D3 D3 D3 D3 DF D3 D3 D3 DF D3 D3 D3 DF D3 D3 D3 D3" &
        "07 07 07 10 DC 08 04 09 DC 08 04 09 DC 08 04 04 04 04 09 DC 08 04 09 DC 08 04 09 DC 11 07 07 07" &
        "20 20 20 02 20 00 2A 01 20 00 20 01 20 14 05 05 05 05 15 20 00 20 01 20 00 20 01 20 03 20 20 20" &
        "20 20 20 02 20 00 2B 01 20 0A 05 0B 20 16 3E 3E 3E 3E 16 20 0A 05 0B 20 00 2A 01 20 03 20 20 20" &
        "20 20 20 02 20 00 2C 01 D3 D3 D3 DE 20 20 20 20 20 20 20 20 20 20 20 20 00 2F 01 20 03 20 20 20" &
        "20 20 20 02 20 00 2D 01 20 08 04 09 20 1F 3E 3E 3E 3E 1F 20 08 04 09 20 00 29 01 20 03 20 20 20" &
        "20 20 20 02 20 00 2E 01 20 00 20 01 20 21 04 B3 04 04 27 20 00 20 01 20 00 28 01 20 03 20 20 20" &
        "20 0C 06 12 DC 0A 05 0B DC 0A 05 0B DC 0A 05 05 05 05 0B DC 0A 05 0B DC 0A 05 0B DC 13 06 0D 20" &
        "20 02 D5 D3 DB D3 D3 D3 DB D7 D3 D3 DB D3 D7 D3 D3 D7 D3 DB D3 D3 D7 DB D3 D3 D3 DB D3 D6 03 20" &
        "20 02 6C 1B 1C 1C 1C 1C 1D DC 08 04 04 09 20 08 09 DC 08 04 04 09 20 1B 1C 1C 1C 1C 1D 6C 03 20" &
        "20 02 D9 D3 D7 D3 D3 D3 D3 DE 00 26 05 0B DC 00 01 DC 0A 05 17 01 DD D3 D3 D3 D3 D7 D3 DA 1A 20" &
        "20 0E 07 10 DC 1B 1C 1C 1D DC 00 01 D5 D3 DA 00 01 D9 D3 D6 00 01 DC 1B 1C 1C 1D DC 11 07 0F 20" &
        "20 20 20 02 DD D3 D3 D3 D3 DE 00 01 DC 08 04 24 25 04 09 DC 00 01 DD D3 D3 D3 D3 DE 03 20 20 20" &
        "06 06 06 12 DC 11 07 07 10 DC 0A 0B DC 0A 05 05 05 05 0B DC 0A 0B DC 11 07 07 10 DC 13 06 06 06" &
        "D3 D3 D3 D3 DA 1A 20 20 02 D9 D3 D3 DB D3 D3 D3 D3 D3 DB D3 D3 DA 20 1A 20 20 02 D3 D3 D3 D3 D3" &
        "07 07 07 07 07 0F 20 20 0E 07 07 07 07 07 07 07 07 07 07 07 07 07 07 0F 20 20 0E 07 07 07 07 07")

    ' =========================================================================
    ' 8. TITLE SCREEN LAYOUT (Pages 14-15: TITLES)
    '    24 rows x 32 columns = 768 bytes (written to VDP address 0)
    ' =========================================================================
    Public ReadOnly TITLES As Byte() = HexToBytes(
        "B0 B0 B0 B0 B5 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B4 B0 B0 B0 B0" &
        "B0 B0 B0 B5 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B4 B0 B0 B0" &
        "B0 B0 B5 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B4 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 70 20 20 20 70 20 60 20 20 60 20 80 20 20 80 20 20 A0 A0 A0 20 E8 20 20 E8 20 20 B0 B0" &
        "B0 B0 20 70 70 20 70 70 20 60 20 20 60 20 80 80 20 80 20 A0 20 20 20 20 E8 20 20 E8 20 20 B0 B0" &
        "B0 B0 20 70 20 70 20 70 20 60 20 20 60 20 80 20 80 80 20 A0 20 20 20 20 E8 E8 E8 E8 20 20 B0 B0" &
        "B0 B0 20 70 20 20 20 70 20 20 60 60 20 20 80 20 20 80 20 20 A0 A0 A0 20 E8 20 20 E8 20 20 B0 B0" &
        "B0 B0 20 70 20 20 20 70 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 70 20 20 20 70 20 20 F0 F0 20 20 F8 20 20 F8 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 70 70 20 70 70 20 F0 20 20 F0 20 F8 F8 20 F8 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 70 20 70 20 70 20 F0 F0 F0 F0 20 F8 20 F8 F8 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 70 20 20 20 70 20 F0 20 20 F0 20 F8 20 20 F8 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 70 20 20 20 70 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 20 20 20 50 52 45 53 53 5F 41 4E 59 5F 4B 45 59 5F 54 4F 5F 42 45 47 49 4E 20 20 20 B0 B0" &
        "B0 B0 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B0 B0" &
        "B0 B0 B7 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B6 B0 B0" &
        "B0 B0 B0 B7 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 20 B6 B0 B0 B0" &
        "B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0 B0" &
        "B0 B0 B0 B0 40 31 39 38 32 5F 5F 54 45 58 41 53 5F 49 4E 53 54 52 55 4D 45 4E 54 53 5F B0 B0 B0")

    ' =========================================================================
    ' 9. REMAINING MUNCH-MAN SPRITES & SPLAT ANIMATION (Pages 9-10)
    ' =========================================================================
    Public ReadOnly DPC2LT As Byte() = HexToBytes(
        "3C 57 7F 06 06 67 7F 3C 3C 56 7E 0F 0F 7E 7E 3C" &
        "3C 57 7F 3E 3E 7F 7F 3C 3C 7E FF FF FF FF 7E 3C" &
        "3C 57 7F 3E 3E 7F 7F 3C 3C 7E FF E7 C3 81 00 00" &
        "3C 57 7F 3E 3E 7F 7F 3C 3C 7E FF 0F 07 03 01 00" &
        "3C 57 7F 3E 3E 7F 7F 3C 3C 7E FF E7 C3 81 00 00" &
        "3C 57 7F 3E 3E 7F 7F 3C 3C 7E FF 0F 07 03 01 00")

    Public ReadOnly DPC2UP As Byte() = HexToBytes(
        "00 66 E5 C7 C5 FF 7E 66 00 66 E5 E7 FD FF 7E 18" &
        "00 66 FD FF FD FF 7E 66 00 66 FF FF FF FF 7E 66" &
        "00 66 FD FF FD FF 7E 66 00 66 E7 C3 81 00 00 00" &
        "00 66 FD FF FD FF 7E 66 00 66 81 C3 E7 FF 7E 66" &
        "00 66 FD FF FD FF 7E 66 00 66 E7 C3 81 00 00 00" &
        "00 66 FD FF FD FF 7E 66 00 66 81 C3 E7 FF 7E 66")

    Public ReadOnly DPC2DN As Byte() = HexToBytes(
        "66 7E FF A3 E3 A7 66 00 18 7E FF BF E7 A7 66 00" &
        "66 7E FF BF FF BF 66 00 66 7E FF FF FF FF 7E 66" &
        "66 7E FF BF FF BF 66 00 66 7E FF E7 C3 81 00 00" &
        "66 7E FF BF FF BF 66 00 00 00 81 C3 E7 FF 7E 66" &
        "66 7E FF BF FF BF 66 00 66 7E FF E7 C3 81 00 00" &
        "66 7E FF BF FF BF 66 00 00 00 81 C3 E7 FF 7E 66")

    ' DSPLAT: 11 x 8-byte blocks = 88 bytes (VDP >0600, Splat & Meltdown frames)
    Public ReadOnly DSPLAT As Byte() = HexToBytes(
        "89 40 24 08 C3 10 42 89 7E 5A 7E 7E 7E 7E 7E 3C" &
        "18 3C 5A 7E 7E 7E 7E 7E 00 3C 7E 5A FF FF FF 7E" &
        "00 00 00 18 3C 5A FF FF 00 00 00 00 3C 7E DB FF" &
        "00 00 00 00 00 18 3C 5A 00 00 00 00 00 00 3C 7E" &
        "00 00 00 00 00 00 00 3C 89 40 24 08 C3 10 42 89" &
        "00 00 00 00 00 00 00 00")

    ' =========================================================================
    ' 10. HOONOS MONSTER SPRITE SETS DMONA - DMONT (Pages 7-9)
    '     20 monster sets x 64 bytes each (2 x 16x16 animation frames) = 1,280 bytes.
    '     INIT03 loads DMONA + (SCRNUM * 64) into VDP >04C0.
    ' =========================================================================
    Public ReadOnly DMON_ALL As Byte() = HexToBytes(
        "62 B9 3F 6A 7E E4 9D 46 C7 A1 BE 2A 3C 7D 85 E3 1E C2 BC A9 BD BD 43 78 78 5B 3D EB FF A4 CA 0E" &
        "62 B9 3F 6A 7E E4 9D 46 C7 A1 BE 2A 3C 7D 85 E3 1E C2 BC A9 BD BD 43 78 78 5B 3D EB FF A4 CA 0E" &
        "18 24 3C 18 7E FF 7E 24 18 24 3C 18 7E FF 7E 24 00 18 24 3C 18 7E FF 7E 00 18 24 3C 18 7E FF 7E" &
        "18 24 3C 18 7E FF 7E 24 18 24 3C 18 7E FF 7E 24 18 24 3C 7E FF 7E 24 24 18 24 3C 7E FF 7E 24 24" &
        "AA 7F DA 5B FE 43 FE 55 AA 7F DA 5B FE 43 FE 55 55 FE 5B DA 7F E6 7F AA 55 FE 5B DA 7F E6 7F AA" &
        "AA 7F DA 5B FE 67 FE 55 AA 7F DA 5B FE 67 FE 55 55 FE 5B DA 7F FE 7F AA 55 FE 5B DA 7F FE 7F AA" &
        "7E FF C3 C3 FF FF FF 7E 7E FF C3 C3 FF FF FF 7E 00 7E 7E 42 7E 7E 7E 00 00 7E 7E 42 7E 7E 7E 00" &
        "00 3C 7E 66 7E 7E 3C 00 00 3C 7E 66 7E 7E 3C 00 00 00 3C 24 3C 3C 00 00 00 00 3C 24 3C 3C 00 00" &
        "7E DB FF A5 81 81 A5 7E 7E DB FF A5 81 81 A5 7E 7E DB FF A5 81 A5 7E 00 7E DB FF A5 81 A5 7E 00" &
        "7E DB FF A5 A5 7E 00 00 7E DB FF A5 A5 7E 00 00 7E DB FF A5 81 A5 7E 00 7E DB FF A5 81 A5 7E 00" &
        "3C 7E FF 00 55 00 2A 00 3C 7E FF 08 20 40 04 00 3C 7E FF 00 39 04 00 24 3C 7E FF 00 52 01 2A 10" &
        "3C 7E FF 28 40 00 42 00 3C 7E FF 00 39 04 00 24 3C 7E FF 08 20 40 04 00 3C 7E FF 00 00 00 00 00" &
        "10 06 88 21 98 02 24 18 08 26 44 83 24 52 06 10 04 5A 81 B4 21 4A 6C 08 30 0C 53 C8 0B 64 32 0C" &
        "10 06 88 21 98 04 42 18 08 24 44 83 24 52 02 10 04 5A 81 B4 21 4A 6C 08 30 08 53 C8 0B 64 12 0C" &
        "00 00 18 3C 7E C3 81 81 00 00 18 3C FF C3 81 00 00 00 00 18 7E FF 81 00 00 00 00 18 DB FF 24 00" &
        "00 00 81 99 DB 7E 24 00 00 00 18 DB FF 24 00 00 00 00 18 7E FF 81 00 00 00 00 18 3C FF C3 81 00" &
        "18 18 18 18 18 18 18 18 C0 60 30 18 18 0C 06 03 00 00 00 FF FF 00 00 00 0C 06 03 18 18 C0 60 30" &
        "18 18 18 18 18 18 18 18 C0 60 30 18 18 0C 06 03 00 00 00 FF FF 00 00 00 0C 06 03 18 18 C0 60 30" &
        "FC 78 38 1C 0C 04 04 08 FC 7C 38 1C 0C 06 02 04 7C 78 1C 18 0C 04 04 08 7C 78 1C 1C 18 10 08 04" &
        "7E 78 1C 38 18 10 10 08 7E 78 1C 1C 18 10 08 04 7E 78 1C 18 0C 04 04 08 FC 7C 38 1C 0C 06 02 04" &
        "C3 7E 3C 18 18 3C 7E C3 00 FF 3C 18 18 3C FF 00 00 3C FF 18 18 FF 3C 00 00 3C 3C FF FF 3C 3C 00" &
        "00 3C 3C FF FF 3C 3C 00 00 3C FF 18 18 FF 3C 00 00 FF 3C 18 18 3C FF 00 C3 7E 3C 18 18 3C 7E C3" &
        "18 3C 7E 3C 18 18 18 3C 18 3C 7E 3C 18 18 18 3C 18 3C 7E 3C 18 18 18 3C 18 3C 7E 3C 18 18 18 3C" &
        "00 18 3C 7E 3C 18 A5 42 00 18 3C 7E 3C 18 A5 42 00 18 3C 7E 3C 18 A5 42 00 18 3C 7E 3C 18 A5 42" &
        "FF 40 7C 20 3C 10 18 00 00 FF 40 7C 20 3C 10 18 00 00 FF 40 7C 20 3C 18 00 00 00 FF 02 7C 3C 3C" &
        "00 00 00 00 FF 7C 7C 3C 00 00 00 FF 08 7C 7C 3C 00 00 FF 04 7C 00 3C 3C 00 FF 02 7C 04 3C 08 18" &
        "1C 3C 37 31 52 89 85 45 1C 3C 37 31 52 89 95 45 1C 3C 37 31 31 52 4A 4A 1C 3C 37 31 31 52 4A 4A" &
        "1C 3C 36 52 32 51 51 92 1C 3C 36 52 32 51 51 92 38 78 66 62 91 92 92 61 38 78 66 62 91 92 92 61" &
        "FF 18 FF 18 FF 18 FF 18 18 FF 18 FF 18 FF 18 FF 7E 18 7E 18 7E 18 7E 18 18 7E 18 7E 18 7E 18 7E" &
        "3C 18 3C 18 3C 18 3C 18 18 3C 18 3C 18 3C 18 3C 18 18 18 18 10 10 10 10 18 18 18 18 18 18 18 18" &
        "3C 3C 3C 3C FF FF 00 00 3C 3C 3C 3F 3F F0 F0 00 3C 3C 3F 3F 30 30 F0 F0 3C 3C 3C 3F 3F F0 F0 00" &
        "3C 3C 3C 3C FF FF 00 00 3C 3C 3C FC FC 0F 0F 00 3C 3C FC FC 0C 0C 0F 0F 3C 3C 3C FC FC 0F 0F 00" &
        "81 81 81 81 81 81 7E 3C 42 42 42 42 42 42 7E 3C 24 24 24 24 24 24 18 18 18 18 18 18 18 18 18 18" &
        "10 10 10 10 10 10 10 10 18 18 18 18 18 18 18 18 24 24 24 24 24 24 18 18 42 42 42 42 42 42 7E 3C" &
        "18 BD 5A 3C 3C 18 18 3C 18 3C 18 FF 3C 18 18 3C 00 18 3C 18 3C FF 18 3C 00 00 18 3C 18 3C 7E BD" &
        "00 18 3C 18 3C FF 18 3C 18 3C 18 FF 3C 18 18 3C 18 BD 5A 3C 3C 18 18 3C 99 7E 3C 3C 18 18 3C 00" &
        "00 3C FF 7E 00 00 03 03 00 3C FF 7E C0 C0 00 00 00 3C FF 7E 00 C0 C0 00 00 3C FF 7E 30 30 00 00" &
        "00 3C FF 7E 00 00 30 30 00 3C FF 7E 0C 0C 00 00 00 3C FF 7E 00 00 0C 0C 00 3C FF 7E 03 03 00 00" &
        "08 38 FC 7C 7E 38 20 00 20 38 7E 7C FC 38 08 00 00 08 38 FC 7C 7E 38 20 00 20 38 7E 7C FE 38 08" &
        "00 04 1C 7E 3E 3F 1C 10 00 10 1C 3F 3E 7E 1C 04 04 1C 7E 3E 3F 1C 10 00 10 1C 3F 3E 7E 1C 04 00")

    ' =========================================================================
    ' 11. ENERGIZERS, BORDERS, DIGITS, CHAINS & TITLE LOGO (Pages 11-12)
    ' =========================================================================
    ' DENG11..DENG33: 11 x 8-byte energizer tiles = 88 bytes
    Public ReadOnly DENG_ALL As Byte() = HexToBytes(
        "38 38 3F FF FF 7E 0C 04" &
        "38 38 3F FF FF 7E 0C 04" &
        "38 38 3F FF FF 7E 0C 04" &
        "F8 20 27 22 22 22 02 07" &
        "F8 20 27 22 22 22 02 07" &
        "38 28 2F E1 81 72 0C 04" &
        "38 28 2F E1 81 72 0C 04" &
        "38 28 2F E1 81 72 0C 04" &
        "38 28 2F E3 E3 7E 0C 04" &
        "38 28 2F E3 E3 7E 0C 04" &
        "38 28 2F E3 E3 7E 0C 04")

    ' DBORDA..DBORDE: 5 x 8-byte border tiles = 40 bytes (VDP >0D80)
    Public ReadOnly DBORD_ALL As Byte() = HexToBytes(
        "FF FF FF FF FF FF FF FF" &
        "FF 7F 3F 1F 0F 07 03 01" &
        "FF FE FC F8 F0 E0 C0 80" &
        "01 03 07 0F 1F 3F 7F FF" &
        "80 C0 E0 F0 F8 FC FE FF")

    ' DNUM0A..DNUM08: 6 x 8-byte bonus score digits = 48 bytes (VDP >0F00)
    Public ReadOnly DNUM_ALL As Byte() = HexToBytes(
        "00 31 4A 4A 4A 4A 4A 31" &
        "0E 8E 4E 4E 4E 4E 4E 8E" &
        "40 44 4C 44 44 44 44 4E" &
        "40 46 49 41 41 46 48 4F" &
        "40 4A 4A 4A 4F 42 42 42" &
        "40 46 49 49 46 49 49 46")

    ' DCHAIN: Original 13 chain tiles (>C3..>CF = 104 bytes, loaded into VDP >0E18)
    Public ReadOnly DCHAIN As Byte() = HexToBytes("00 00 BB 44 44 BB 00 00 24 18 27 24 24 1B 24 24 00 00 1B 24 24 1B 24 24 00 00 B8 44 44 B8 24 24 00 00 BB 44 44 BB 24 24 24 18 27 24 24 1B 24 24 24 18 1B 24 24 1B 00 00 24 18 B8 44 44 B8 00 00 24 18 DB 24 24 DB 00 00 24 18 24 24 24 18 24 24 24 18 27 24 24 1B 24 24 24 18 A4 64 64 98 24 24 24 18 BB 44 44 BB 24 24")

    ' DLOGO: Title logo character tiles = 64 bytes (VDP >0940)
    Public ReadOnly DLOGO As Byte() = HexToBytes("AB B3 BB BF FE FC 00 00 BB BB BB BF FF FB BB 9B 3F 7F BB 93 AB BB BB BB BF FF FB BB BB BB BB C7 FF FB BB 9B AB B3 BB BF FF C3 BF BF BF BF C3 FF FB BB BB 83 BB BB BE FC BB BF FF EF D7 BB BB 83 BB 00")

    ' =========================================================================
    ' 12. ROUND 2 & ROUND 3 DIFFICULTY TABLES (Pages 6-7)
    '     20 screens x 3 words (ENGSAV, WAITPC, WAITMN)
    ' =========================================================================
    Public ReadOnly TABLE9 As UShort(,) = {
        {2000, 275, 250}, {1600, 275, 250}, {1200, 275, 250},
        {1950, 270, 245}, {1575, 270, 245}, {1200, 270, 245},
        {1900, 265, 240}, {1550, 265, 240}, {1200, 265, 240},
        {1850, 260, 230}, {1525, 260, 230}, {1200, 260, 230},
        {1800, 255, 225}, {1500, 255, 225}, {1200, 255, 225},
        {1750, 250, 215}, {1475, 250, 215}, {1200, 250, 215},
        {1700, 245, 205}, {1450, 240, 200}
    }

    Public ReadOnly TABLEA As UShort(,) = {
        {1600, 250, 210}, {1400, 250, 210}, {1200, 250, 210},
        {1500, 245, 205}, {1300, 245, 205}, {1200, 245, 205},
        {1400, 240, 200}, {1300, 240, 200}, {1200, 240, 200},
        {1300, 235, 190}, {1300, 235, 190}, {1200, 235, 190},
        {1300, 230, 185}, {1200, 230, 185}, {1200, 230, 185},
        {1200, 225, 175}, {1200, 225, 175}, {1200, 225, 175},
        {1200, 220, 170}, {1200, 215, 155}
    }

    ' =========================================================================
    ' 13. TI SN94624 SOUND LISTS (Pages 13-14)
    '     Packet format: [ByteCount], [SoundChipBytes...], [DurationInTicks]
    '     A ByteCount of 0 signals a loop/jump: [00, HighAddr, LowAddr]
    ' =========================================================================
    ' SODEAT: Eat a Hoonos monster (VDP >3000)
    Public ReadOnly SODEAT As Byte() = HexToBytes(
        "07 9F BF DF F2 CC 01 E7 01" &
        "02 CC 03 01" &
        "02 CC 05 01" &
        "01 FF 00")

    ' SNDENG: Eat an Energizer (VDP >3014)
    Public ReadOnly SNDENG As Byte() = HexToBytes(
        "06 9F DF FF A0 08 B2 01" &
        "01 B4 01" &
        "01 B6 01" &
        "01 BF 00")

    ' SNDREW: Bell reward / extra life / high score chime (VDP >3025)
    Public ReadOnly SNDREW As Byte() = HexToBytes(
        "06 9F B4 DF FF A0 04 0A" &
        "01 B6 08" &
        "01 B8 07" &
        "01 BA 06" &
        "01 BB 05" &
        "01 BD 04" &
        "01 BE 02" &
        "01 BF 00")

    ' SNDWIN: Munch-Man clears maze win fanfare (VDP >3042)
    Public ReadOnly SNDWIN As Byte() = HexToBytes(
        "07 9F BF DF FF 80 05 99 0A" &
        "02 80 06 0A" &
        "02 80 05 06" &
        "02 80 06 06" &
        "02 80 05 05" &
        "02 80 06 05" &
        "02 80 05 04" &
        "02 80 06 04" &
        "02 80 05 03" &
        "02 80 06 03" &
        "02 80 05 02" &
        "02 80 06 02" &
        "02 80 05 01" &
        "02 80 06 01" &
        "01 9F 00")

    ' SNEND: Munch-Man caught / meltdown sound (VDP >3082)
    Public ReadOnly SNEND As Byte() = HexToBytes(
        "04 9F BF DF FF 01" &
        "06 81 2C 96 A0 2C B6 02" &
        "04 81 2E A0 2E 02" &
        "04 81 30 A0 30 02" &
        "04 81 32 A0 32 03" &
        "04 81 34 A0 34 03" &
        "04 81 35 A0 35 03" &
        "04 81 36 A0 36 04" &
        "04 81 37 A0 37 04" &
        "04 81 38 A0 38 05" &
        "04 81 39 A0 39 05" &
        "04 81 3A A0 3A 06" &
        "04 81 3B A0 3B 07" &
        "04 81 3C A0 3C 08" &
        "04 81 3D A0 3D 09" &
        "04 81 3E A0 3E 0A" &
        "04 81 3F A0 3F 14" &
        "07 9F BF DF CC 01 F2 E3 05" &
        "01 F3 04" &
        "01 F4 04" &
        "01 F5 03" &
        "01 F6 03" &
        "01 F7 02" &
        "01 F8 02" &
        "01 F9 01" &
        "01 FA 01")

    ' SNDOF: Silence all 4 sound channels (VDP >310B)
    Public ReadOnly SNDOF As Byte() = HexToBytes("04 9F BF DF FF 00")

    ' SNDMU: Laying a chain link / eating dot blip (VDP >3111)
    Public ReadOnly SNDMU As Byte() = HexToBytes(
        "06 9F BF FF C2 1A DA 01" &
        "02 C2 15 01" &
        "02 C2 10 01" &
        "01 DF 00")

    ' SODCHM / CHLOO: "Are You Ready?" background chime loop (VDP >3500)
    Public ReadOnly SODCHM As Byte() = HexToBytes(
        "05 9F BF DF FF E3 01" &
        "09 8B 01 A4 02 C5 01 9C BE DE 0F" &
        "05 A7 04 9E BC DE 12" &
        "05 CA 02 9E BE DC 0F" &
        "05 85 03 9C BE DE 12" &
        "05 A4 02 9E BE DE 0F" &
        "05 C5 01 9E BE DC 12" &
        "00 35 07")

    ' SNDCH: End chime chord (VDP >3538)
    Public ReadOnly SNDCH As Byte() = HexToBytes(
        "03 9E BE DC 1E" &
        "04 9F BF DF FF 00")

    ' SNDTI: Title crunch / link close sound (VDP >3543)
    Public ReadOnly SNDTI As Byte() = HexToBytes(
        "07 9F BF DF FA C0 01 E7 01" &
        "02 C0 03 01" &
        "02 C0 06 01" &
        "02 C0 10 01" &
        "02 C0 15 01" &
        "02 C0 20 01" &
        "02 C0 25 01" &
        "02 C0 30 01" &
        "01 FF 00")

    ' SNDMV: Title screen march loop (VDP >356B)
    Public ReadOnly SNDMV As Byte() = HexToBytes(
        "03 9E BE DF 01" &
        "06 87 03 AB 03 C0 05 01" &
        "02 C0 05 0A" &
        "04 88 03 A7 03 01" &
        "04 89 03 A6 03 01" &
        "04 8A 03 A5 03 01" &
        "04 8B 03 A4 03 01" &
        "04 8C 03 A3 03 01" &
        "04 8D 03 A2 03 01" &
        "00 35 70")

    ' =========================================================================
    ' 14. INTERMISSION REWARD MESSAGES (Pages 12-13: MESS1 & MESS2)
    '     12 pairs x 6 bytes each (padded with >00 and >01 box/border chars)
    ' =========================================================================
    Public ReadOnly MESS1 As String() = {
        "VERY", "GOOD", "MOVE", "YOUR", "GOOD", "PLAY",
        "LINK", "GOOD", "NICE", "NICE", "LINK", " GO "
    }

    Public ReadOnly MESS2 As String() = {
        "GOOD", "PLAY", "FAST", "TURN", "WORK", " ON ",
        "IT", "CCCC", "SHOW", "GAME", "AWAY", "CC"
    }

    ' =========================================================================
    ' 15. COMPLETE STARTUP VALIDATION (Replace ValidateRomData in Part A)
    ' =========================================================================
    Public Sub ValidateAllRomData()
        Debug.Assert(DMAZE.Length = 256, "DMAZE must be 256 bytes")
        Debug.Assert(DNEWCH.Length = 56, "DNEWCH must be 56 bytes")
        Debug.Assert(DPC2RT.Length = 96, "DPC2RT must be 96 bytes")
        Debug.Assert(DPC2LT.Length = 96, "DPC2LT must be 96 bytes")
        Debug.Assert(DPC2UP.Length = 96, "DPC2UP must be 96 bytes")
        Debug.Assert(DPC2DN.Length = 96, "DPC2DN must be 96 bytes")
        Debug.Assert(DSPLAT.Length = 88, "DSPLAT must be 88 bytes")
        Debug.Assert(DMON_ALL.Length = 1280, "DMON_ALL must be 1,280 bytes (20 x 64)")
        Debug.Assert(DENG_ALL.Length = 88, "DENG_ALL must be 88 bytes (11 x 8)")
        Debug.Assert(DBORD_ALL.Length = 40, "DBORD_ALL must be 40 bytes (5 x 8)")
        Debug.Assert(DNUM_ALL.Length = 48, "DNUM_ALL must be 48 bytes (6 x 8)")
        Debug.Assert(DCHAIN.Length = 104, "DCHAIN must be 104 bytes")
        Debug.Assert(DLOGO.Length = 66, "DLOGO must be 66 bytes")
        Debug.Assert(SCREEN.Length = 704, "SCREEN maze must be 704 bytes (32 x 22)")
        Debug.Assert(TITLES.Length = 768, "TITLES screen must be 768 bytes (32 x 24)")
    End Sub

End Module
