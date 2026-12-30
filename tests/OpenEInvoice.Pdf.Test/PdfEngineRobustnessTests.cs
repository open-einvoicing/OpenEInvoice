/*
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 *
 * See the NOTICE file distributed with this work for additional
 * information regarding copyright ownership.
 */
using System.IO.Compression;
using System.Text;
using OpenEInvoice.Pdf.Engine;
using OpenEInvoice.Pdf.Rendering;

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// Stream filters, images and the tolerance of the PDF reader for unusual and damaged files
/// </summary>
[TestClass]
public sealed class PdfEngineRobustnessTests
{
    private static byte[] _Latin1(string text) => Encoding.Latin1.GetBytes(text);

    private static PdfObject _Parse(string text) => new PdfParser(_Latin1(text), null).ReadObject();

    private static PdfDictionary _Predictor(int predictor, int columns, int colors = 1, int bits = 8) => new()
    {
        ["Predictor"] = new PdfInteger(predictor),
        ["Columns"] = new PdfInteger(columns),
        ["Colors"] = new PdfInteger(colors),
        ["BitsPerComponent"] = new PdfInteger(bits)
    };


    // filters

    [TestMethod]
    public void PngPredictorsDecode()
    {
        // one row each: Sub, Average and Paeth
        byte[] rows = [1, 1, 1, 1, 3, 1, 1, 1, 4, 1, 1, 1];
        Assert.AreSequenceEqual(new byte[] { 1, 2, 3, 1, 2, 3, 2, 3, 4 }, PdfFilters.Decode("FlateDecode", PdfFilters.Deflate(rows), _Predictor(15, 3)));
    } // !PngPredictorsDecode()


    [TestMethod]
    public void TiffPredictorDecodesOnlyEightBits()
    {
        byte[] rows = [1, 2, 3, 1, 1, 1, 5, 5, 5, 1, 0, 255];
        Assert.AreSequenceEqual(new byte[] { 1, 2, 3, 2, 3, 4, 5, 5, 5, 6, 5, 4 }, PdfFilters.Decode("Fl", PdfFilters.Deflate(rows), _Predictor(2, 2, colors: 3)));
        Assert.ThrowsExactly<NotSupportedException>(() => PdfFilters.Decode("Fl", PdfFilters.Deflate(rows), _Predictor(2, 2, bits: 16)));
    } // !TiffPredictorDecodesOnlyEightBits()


    [TestMethod]
    public void LzwDecodesTheExampleOfTheStandard()
    {
        // ISO 32000-1, 7.4.4.2, example 1
        byte[] encoded = [0x80, 0x0B, 0x60, 0x50, 0x22, 0x0C, 0x0C, 0x85, 0x01];
        Assert.AreSequenceEqual(new byte[] { 45, 45, 45, 45, 45, 65, 45, 45, 45, 66 }, PdfFilters.Decode("LZWDecode", encoded, null));
    } // !LzwDecodesTheExampleOfTheStandard()


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LzwDecodesAllCodeLengths(bool earlyChange)
    {
        var random = new Random(1);
        var data = Enumerable.Range(0, 30000).Select(_ => (byte)random.Next(12)).ToArray();
        var parms = new PdfDictionary { ["EarlyChange"] = new PdfInteger(earlyChange ? 1 : 0) };

        Assert.AreSequenceEqual(data, PdfFilters.Decode("LZW", _LzwEncode(data, earlyChange), parms));
    } // !LzwDecodesAllCodeLengths()


    [TestMethod]
    public void DamagedLzwDataIsDecodedAsFarAsPossible()
    {
        // clear table, 'A', then code 400, which is not in the table yet: 100000000 001000001 110010000
        Assert.AreSequenceEqual([.. "A"u8], PdfFilters.Decode("LZW", [0x80, 0x10, 0x72, 0x00], null));
        // the end of data code is missing
        Assert.AreSequenceEqual([.. "A"u8], PdfFilters.Decode("LZW", [0x80, 0x10, 0x40], null));
    } // !DamagedLzwDataIsDecodedAsFarAsPossible()


    private static byte[] _LzwEncode(byte[] data, bool earlyChange)
    {
        var output = new List<byte>();
        long bits = 0;
        var bitCount = 0;
        var width = 9;
        void Emit(int code)
        {
            bits = ((bits << width) | (uint)code) & 0xFFFFFFFFFF;
            bitCount += width;
            while (bitCount >= 8)
            {
                output.Add((byte)(bits >> (bitCount - 8)));
                bitCount -= 8;
            }
        }

        var table = new Dictionary<string, int>();
        void Reset()
        {
            table.Clear();
            for (var i = 0; i < 256; i++)
            {
                table[((char)i).ToString()] = i;
            }
        }

        Reset();
        Emit(256);
        var next = 258;
        var current = string.Empty;
        foreach (var value in data)
        {
            var extended = current + (char)value;
            if (table.ContainsKey(extended))
            {
                current = extended;
                continue;
            }

            Emit(table[current]);
            // the decoder is one entry behind the encoder
            var limit = next + (earlyChange ? 1 : 0);
            width = limit >= 2048 ? 12 : limit >= 1024 ? 11 : limit >= 512 ? 10 : 9;
            table[extended] = next++;
            current = ((char)value).ToString();
            if (next == 4094)
            {
                Emit(256);
                Reset();
                next = 258;
                width = 9;
            }
        }

        Emit(table[current]);
        var last = next + (earlyChange ? 1 : 0);
        width = last >= 2048 ? 12 : last >= 1024 ? 11 : last >= 512 ? 10 : 9;
        Emit(257);
        output.Add((byte)(bits << (8 - bitCount)));
        return [.. output];
    } // !_LzwEncode()


    [TestMethod]
    public void RunLengthDecodes()
    {
        Assert.AreSequenceEqual([.. "abcxxxx"u8], PdfFilters.Decode("RunLengthDecode", [2, (byte)'a', (byte)'b', (byte)'c', 253, (byte)'x', 128, 1, 2], null));
        Assert.AreSequenceEqual([.. "ab"u8], PdfFilters.Decode("RL", [9, (byte)'a', (byte)'b'], null), "truncated data");
    } // !RunLengthDecodes()


    [TestMethod]
    public void AsciiFiltersSkipWhitespaceAndFillUp()
    {
        Assert.AreSequenceEqual(new byte[] { 0x4A, 0xB0 }, PdfFilters.Decode("AHx", _Latin1("4 a\nB"), null));
        Assert.AreSequenceEqual(new byte[4].Concat("Hello"u8.ToArray()), PdfFilters.Decode("A85", _Latin1("<~z87cU\nRDZ~>"), null));
    } // !AsciiFiltersSkipWhitespaceAndFillUp()


    [TestMethod]
    public void FilterChainUsesTheParametersOfEachFilter()
    {
        var stream = new PdfDictionary
        {
            ["Filter"] = new PdfArray([new PdfName("ASCIIHexDecode"), new PdfName("FlateDecode")]),
            ["DecodeParms"] = new PdfArray([PdfNull.Instance, _Predictor(12, 2)]),
            StreamData = _Latin1(Convert.ToHexString(PdfFilters.Deflate([2, 1, 2, 2, 3, 4])) + ">")
        };
        Assert.AreSequenceEqual(new byte[] { 1, 2, 4, 6 }, stream.DecodeStream());

        stream["Filter"] = new PdfInteger(1);
        Assert.ThrowsExactly<InvalidDataException>(() => PdfFilters.Decode(stream));
        stream["Filter"] = new PdfName("JBIG2Decode");
        Assert.ThrowsExactly<NotSupportedException>(() => PdfFilters.Decode(stream));
        Assert.AreSequenceEqual(new byte[] { 1 }, PdfFilters.Decode("Crypt", [1], null));
    } // !FilterChainUsesTheParametersOfEachFilter()


    [TestMethod]
    public void DamagedFlateDataIsDecodedAsFarAsPossible()
    {
        var data = new byte[100000];
        new Random(1).NextBytes(data);
        var compressed = PdfFilters.Deflate(data);
        // an invalid block type in the middle of the data
        var damaged = compressed.Take(40000).Concat(Enumerable.Repeat((byte)0xFF, 60000)).ToArray();

        var decoded = PdfFilters.Inflate(damaged);

        Assert.IsGreaterThan(0, decoded.Length);
        Assert.AreSequenceEqual(data.Take(16384), decoded.Take(16384));
    } // !DamagedFlateDataIsDecodedAsFarAsPossible()


    // parser

    [TestMethod]
    public void ParsesRareStringEscapes()
    {
        Assert.AreEqual("\r\t\b\fq", Encoding.Latin1.GetString(((PdfString)_Parse(@"(\r\t\b\f\q)")).Value));
        Assert.AreEqual("ab", Encoding.Latin1.GetString(((PdfString)_Parse("(a\\\nb)")).Value), "line continuation");
        Assert.AreEqual("a\nb", Encoding.Latin1.GetString(((PdfString)_Parse("(a\rb)")).Value), "line ends are read as LF");
        Assert.AreEqual("open", Encoding.Latin1.GetString(((PdfString)_Parse("(open")).Value));
        Assert.AreEqual("open", Encoding.Latin1.GetString(((PdfString)_Parse("(open\\")).Value));
    } // !ParsesRareStringEscapes()


    [TestMethod]
    [DataRow("--5", -5.0)]
    [DataRow("4.-5", 4.5)]
    [DataRow("+.5", 0.5)]
    [DataRow("-.", 0.0)]
    public void ParsesDamagedNumbers(string text, double expected)
    {
        Assert.AreEqual(expected, ((PdfReal)_Parse(text)).Value);
    } // !ParsesDamagedNumbers()


    [TestMethod]
    public void ParsesUnterminatedStructures()
    {
        Assert.AreEqual(2, ((PdfArray)_Parse("[1 2")).Count);
        var dictionary = (PdfDictionary)_Parse("<</A [1 2 >>");
        Assert.AreEqual(2, dictionary.GetArray("A").Count, "the ] is missing");
        Assert.AreEqual(1, ((PdfDictionary)_Parse("<</A 1")).GetInteger("A"));
        Assert.AreEqual(2, ((PdfDictionary)_Parse("<</A 1 (no key) /B 2>>")).GetInteger("B"));
        Assert.AreEqual(1, ((PdfDictionary)_Parse("<</A 1 endobj")).GetInteger("A"));
        Assert.IsFalse(((PdfBoolean)_Parse("false")).Value);
    } // !ParsesUnterminatedStructures()


    [TestMethod]
    public void RejectsWhatIsNoObject()
    {
        Assert.ThrowsExactly<PdfFormatException>(() => _Parse("  "));
        Assert.ThrowsExactly<PdfFormatException>(() => _Parse("nonsense"));
        Assert.ThrowsExactly<PdfFormatException>(() => _Parse(")"));
        Assert.ThrowsExactly<PdfFormatException>(() => _Parse(new string('[', 100000)), "must not overflow the stack");
    } // !RejectsWhatIsNoObject()


    // files

    private const string Page = "3 0 obj\n<</Type/Page/Parent 2 0 R/Contents 4 0 R>>\nendobj\n";
    private const string Pages = "2 0 obj\n<</Type/Pages/Count 1/Kids[3 0 R]/Resources<</Marker true>>>>\nendobj\n";
    private const string Catalog = "1 0 obj\n<</Type/Catalog/Pages 2 0 R>>\nendobj\n";
    private const string Contents = "4 0 obj\n<</Length 3>>\nstream\nq Q\nendstream\nendobj\n";


    private static void _AssertOnePage(PdfFile file, string contents = "q Q")
    {
        var page = file.GetPages().Single();
        Assert.AreEqual(contents, Encoding.Latin1.GetString(page.GetDictionary("Contents").DecodeStream()));
        Assert.IsNotNull(PdfFile.GetInheritedAttribute(page, "Resources"));
        Assert.IsNull(PdfFile.GetInheritedAttribute(page, "MediaBox"));
    } // !_AssertOnePage()


    [TestMethod]
    [DataRow("", DisplayName = "no trailer")]
    [DataRow("trailer\n<</Root 1 0 R>>\n", DisplayName = "no cross-reference")]
    [DataRow("trailer\n<</Root 9 0 R>>\n", DisplayName = "trailer with missing catalog")]
    [DataRow("trailer\n)\ntrailer\n<</Root 1 0 R>>\n", DisplayName = "damaged trailer")]
    [DataRow("xref\n0 1\nbroken\ntrailer\n<</Root 1 0 R>>\nstartxref\n{0}\n%%EOF", DisplayName = "damaged entry")]
    [DataRow("xref\n0 x\ntrailer\n<</Root 1 0 R>>\nstartxref\n{0}\n%%EOF", DisplayName = "damaged section")]
    [DataRow("xref\n0 0\n<</Root 1 0 R>>\nstartxref\n{0}\n%%EOF", DisplayName = "keyword trailer missing")]
    [DataRow("xref\n0 0\ntrailer\n[1]\nstartxref\n{0}\n%%EOF", DisplayName = "trailer is no dictionary")]
    [DataRow("9 0 obj\n<</Type/XRef/Root 1 0 R/Length 0>>\nstream\n\nendstream\nendobj\nstartxref\n{0}\n%%EOF", DisplayName = "cross-reference stream without /W")]
    [DataRow("9 0 obj\n<</Type/XRef/W[1 2]/Root 1 0 R/Length 0>>\nstream\n\nendstream\nendobj\nstartxref\n{0}\n%%EOF", DisplayName = "short /W")]
    [DataRow("9 0 obj\n<</Type/XRef/W[1 9 1]/Root 1 0 R/Length 0>>\nstream\n\nendstream\nendobj\nstartxref\n{0}\n%%EOF", DisplayName = "invalid /W")]
    public void RebuildsTheCrossReference(string end)
    {
        const string body = "%PDF-1.7\n" + Catalog + Pages + Page + Contents;

        var file = PdfFile.Open(_Latin1(body + end.Replace("{0}", body.Length.ToString())));

        Assert.IsTrue(file.WasRepaired);
        Assert.AreEqual("1.7", file.HeaderVersion);
        Assert.AreEqual(-1, file.StartXref);
        Assert.IsGreaterThanOrEqualTo(5, file.NextObjectNumber);
        _AssertOnePage(file);
    } // !RebuildsTheCrossReference()


    [TestMethod]
    public void FileWithoutCatalogIsRejected()
    {
        Assert.ThrowsExactly<PdfFormatException>(() => PdfFile.Open(_Latin1("%PDF-1.7\n1 0 obj\n<</Type/Font>>\nendobj\n")));
        Assert.ThrowsExactly<PdfFormatException>(() => PdfFile.Open(_Latin1("%PDF-1.7\n")));
    } // !FileWithoutCatalogIsRejected()


    [TestMethod]
    [DataRow("4 0 obj\n<</Length 99>>\nstream\nq Q\nendstream\nendobj\n", DisplayName = "wrong length")]
    [DataRow("4 0 obj\n<<>>\nstream\r\nq Q\r\nendstream\nendobj\n", DisplayName = "no length, CRLF")]
    [DataRow("4 0 obj\n<</Length 4 0 R>>\nstream\nq Q\nendstream\nendobj\n", DisplayName = "length refers to itself")]
    [DataRow("4 0 obj\n<<>>\nstream\nq Q\nendobj\n", DisplayName = "no endstream")]
    public void FindsTheEndOfDamagedStreams(string contents)
    {
        _AssertOnePage(PdfFile.Open(_Latin1("%PDF-1.4\n" + Catalog + Pages + Page + contents + "trailer\n<</Root 1 0 R>>\n")));
    } // !FindsTheEndOfDamagedStreams()


    [TestMethod]
    public void ReadsStreamsThatCannotSeekOrReportAWrongLength()
    {
        var pdf = _Latin1("%PDF-1.4\n" + Catalog + Pages + Page + Contents);

        using var compressed = new MemoryStream(PdfFilters.Deflate(pdf));
        using (var notSeekable = new ZLibStream(compressed, CompressionMode.Decompress))
        {
            _AssertOnePage(PdfFile.Open(notSeekable));
        }

        _AssertOnePage(PdfFile.Open(new WrongLengthStream(pdf, pdf.Length + 100)));
        _AssertOnePage(PdfFile.Open(new WrongLengthStream(pdf, 20)));
        Assert.ThrowsExactly<ArgumentNullException>(() => PdfFile.Open((Stream)null!));
    } // !ReadsStreamsThatCannotSeekOrReportAWrongLength()


    /// <summary>A file that another process shortens or extends while it is read</summary>
    private sealed class WrongLengthStream(byte[] data, long length) : MemoryStream(data)
    {
        public override long Length => length;
    }


    [TestMethod]
    public void PageTreeWithCycleEnds()
    {
        var pages = "2 0 obj\n<</Type/Pages/Kids[2 0 R 3 0 R 3 0 R 5 0 R 9 0 R]/Resources<<>>>>\nendobj\n5 0 obj\n<</Type/Pages>>\nendobj\n";
        _AssertOnePage(PdfFile.Open(_Latin1("%PDF-1.4\n" + Catalog + pages + Page + Contents)));
    } // !PageTreeWithCycleEnds()


    // images

    private static byte[] _Png(int width, int height, int bitDepth, int colorType, byte[] rows, byte[]? palette = null, byte[]? transparency = null, byte interlace = 0)
    {
        var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        void Chunk(string type, byte[] data)
        {
            png.Write([0, 0, (byte)(data.Length >> 8), (byte)data.Length]);
            png.Write(Encoding.ASCII.GetBytes(type));
            png.Write(data);
            png.Write(new byte[4]); // CRC, not checked
        }

        Chunk("IHDR", [0, 0, 0, (byte)width, 0, 0, 0, (byte)height, (byte)bitDepth, (byte)colorType, 0, 0, interlace]);
        if (palette != null)
        {
            Chunk("PLTE", palette);
        }

        if (transparency != null)
        {
            Chunk("tRNS", transparency);
        }

        if (rows.Length > 0)
        {
            Chunk("IDAT", PdfFilters.Deflate(rows));
        }

        Chunk("IEND", []);
        return png.ToArray();
    } // !_Png()


    [TestMethod]
    public void PngWithoutTransparencyIsEmbeddedUnchanged()
    {
        var gray = PdfImageResource.FromBytes(_Png(2, 1, 8, 0, [0, 10, 20])).XObject;
        Assert.AreEqual("DeviceGray", gray.GetName("ColorSpace"));
        Assert.AreSequenceEqual(new byte[] { 10, 20 }, gray.DecodeStream());

        var rgb = PdfImageResource.FromBytes(_Png(1, 1, 8, 2, [0, 1, 2, 3])).XObject;
        Assert.AreEqual("DeviceRGB", rgb.GetName("ColorSpace"));
        Assert.AreEqual(3, rgb.GetDictionary("DecodeParms").GetInteger("Colors"));

        var indexed = PdfImageResource.FromBytes(_Png(2, 1, 1, 3, [0, 0x40], palette: [255, 0, 0, 0, 0, 255])).XObject;
        var colorSpace = indexed.GetArray("ColorSpace");
        Assert.AreEqual("Indexed", ((PdfName)colorSpace.Items[0]).Value);
        Assert.AreEqual(1, ((PdfInteger)colorSpace.Items[2]).Value, "highest index");
        Assert.AreEqual(1, indexed.GetInteger("BitsPerComponent"));
        Assert.IsFalse(indexed.ContainsKey("SMask"));
    } // !PngWithoutTransparencyIsEmbeddedUnchanged()


    [TestMethod]
    public void PngTransparencyBecomesASoftMask()
    {
        // 4 bit indices 0, 1 and 2; index 2 has no transparency entry
        var indexed = PdfImageResource.FromBytes(_Png(3, 1, 4, 3, [0, 0x01, 0x20], palette: [255, 0, 0, 0, 255, 0, 0, 0, 255], transparency: [0, 128])).XObject;
        Assert.AreSequenceEqual(new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255 }, indexed.DecodeStream());
        Assert.AreSequenceEqual(new byte[] { 0, 128, 255 }, indexed.GetDictionary("SMask").DecodeStream());

        // 16 bit gray with alpha: the high bytes are used
        var gray = PdfImageResource.FromBytes(_Png(2, 1, 16, 4, [0, 10, 1, 20, 2, 30, 3, 40, 4])).XObject;
        Assert.AreEqual("DeviceGray", gray.GetName("ColorSpace"));
        Assert.AreSequenceEqual(new byte[] { 10, 30 }, gray.DecodeStream());
        Assert.AreSequenceEqual(new byte[] { 20, 40 }, gray.GetDictionary("SMask").DecodeStream());
    } // !PngTransparencyBecomesASoftMask()


    [TestMethod]
    public void UnsupportedImagesAreRejected()
    {
        byte[] row = [0, 1];
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes([1, 2]));
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes(_Png(1, 1, 8, 0, [])), "no image data");
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes(_Png(0, 1, 8, 0, row)), "no width");
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes(_Png(1, 1, 8, 0, row, interlace: 1)));
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes(_Png(1, 1, 8, 5, row)), "unknown color type");
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes(_Png(1, 1, 8, 3, row)), "no palette");
        Assert.ThrowsExactly<ArgumentException>(() => PdfImageResource.FromBytes([0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xD9]), "JPEG without frame");
    } // !UnsupportedImagesAreRejected()


    [TestMethod]
    public void JpegColorSpaces()
    {
        // a stray byte, a fill byte, the Adobe marker and a progressive CMYK frame
        byte[] cmyk = [0xFF, 0xD8, 0, 0xFF, 0xFF, 0xEE, 0, 14, .. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0, 0xFF, 0xC2, 0, 8, 8, 0, 3, 0, 4, 4, 0xFF, 0xD9];
        var image = PdfImageResource.FromBytes(cmyk);
        Assert.AreEqual((4, 3), (image.Width, image.Height));
        Assert.AreEqual("DeviceCMYK", image.XObject.GetName("ColorSpace"));
        Assert.AreEqual(8, image.XObject.GetArray("Decode").Count, "Adobe stores CMYK inverted");

        var gray = PdfImageResource.FromBytes([0xFF, 0xD8, 0xFF, 0xC0, 0, 8, 8, 0, 3, 0, 4, 1, 0xFF, 0xD9]);
        Assert.AreEqual("DeviceGray", gray.XObject.GetName("ColorSpace"));
    } // !JpegColorSpaces()


    [TestMethod]
    public void HybridPdfDropsImageInterpolationInAnnotations()
    {
        const string image = "<</Type/XObject/Subtype/Image/Width 1/Height 1/BitsPerComponent 8/ColorSpace/DeviceGray/Interpolate true/Length 1>>\nstream\nx\nendstream\nendobj\n";
        const string form = "<</Type/XObject/Subtype/Form/BBox[0 0 1 1]/Resources<</XObject<</Im {0} 0 R>>>>/Length 6>>\nstream\n/Im Do\nendstream\nendobj\n";
        var source = "%PDF-1.7\n1 0 obj\n<</Type/Catalog/Pages 2 0 R/Names<</Dests<</Names[(top) [3 0 R /Fit]]>>>>>>\nendobj\n" + Pages
            + "3 0 obj\n<</Type/Page/Parent 2 0 R/MediaBox[0 0 100 100]/Contents 4 0 R/Annots["
            + "<</Type/Annot/Subtype/Stamp/F 4/Rect[0 0 9 9]/AP<</N 5 0 R>>>> <</Type/Annot/Subtype/Widget/F 4/Rect[0 0 9 9]/AP<</N<</On 6 0 R>>>>>>]>>\nendobj\n" + Contents
            + "5 0 obj\n" + form.Replace("{0}", "7") + "6 0 obj\n" + form.Replace("{0}", "8") + "7 0 obj\n" + image + "8 0 obj\n" + image + "trailer\n<</Root 1 0 R>>\n";
        using var output = new MemoryStream();

        InvoicePdfProcessor.SaveToPdf(output, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, new MemoryStream(_Latin1(source)), InvoiceProvider.CreateInvoice());

        var file = PdfFile.Open(output.ToArray());
        var annotations = file.GetPages().Single().GetArray("Annots");
        var stamp = ((PdfDictionary)annotations.Get(0)).GetDictionary("AP").GetDictionary("N");
        var widget = ((PdfDictionary)annotations.Get(1)).GetDictionary("AP").GetDictionary("N").GetDictionary("On");
        foreach (var appearance in new[] { stamp, widget })
        {
            var written = appearance.GetDictionary("Resources").GetDictionary("XObject").GetDictionary("Im");
            Assert.AreEqual(1, written.GetInteger("Width"));
            Assert.IsFalse(written.Get("Interpolate") is PdfBoolean { Value: true }, "PDF/A does not allow image interpolation");
        }

        Assert.IsNotNull(file.Catalog.GetDictionary("Names").GetDictionary("Dests"), "named destinations are kept");
    } // !HybridPdfDropsImageInterpolationInAnnotations()
}
