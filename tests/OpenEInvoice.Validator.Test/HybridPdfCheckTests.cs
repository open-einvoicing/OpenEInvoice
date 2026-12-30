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

using System.Text;

namespace OpenEInvoice.Validator.Test;

/// <summary>
/// Every built-in check of a hybrid PDF, on a small PDF with one thing changed
/// </summary>
[TestClass]
public class HybridPdfCheckTests
{
    private const string Xmp = "<x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'>"
        + "<rdf:Description xmlns:pdfaid='http://www.aiim.org/pdfa/ns/id/' pdfaid:part='3' pdfaid:conformance='B'/>"
        + "<rdf:Description xmlns:pdfaExtension='http://www.aiim.org/pdfa/ns/extension/' xmlns:pdfaSchema='http://www.aiim.org/pdfa/ns/schema#'><pdfaExtension:schemas>"
        + "<pdfaSchema:namespaceURI>urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#</pdfaSchema:namespaceURI></pdfaExtension:schemas></rdf:Description>"
        + "<rdf:Description xmlns:fx='urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#'><fx:DocumentType>INVOICE</fx:DocumentType>"
        + "<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName><fx:Version>1.0</fx:Version><fx:ConformanceLevel>MINIMUM</fx:ConformanceLevel></rdf:Description></rdf:RDF></x:xmpmeta>";

    /// <summary>A PDF/A-3 with embedded invoice. It has no cross-reference, which the PDF reader rebuilds.</summary>
    private static string _Pdf() => "%PDF-1.7\n"
        + "1 0 obj\n<</Type/Catalog/Pages 2 0 R/Metadata 4 0 R/OutputIntents[<</S/GTS_PDFA1/DestOutputProfile 5 0 R>>]/AF[6 0 R]/Names<</EmbeddedFiles<</Kids[<</Names[(factur-x.xml) 6 0 R]>>]>>>>>>\nendobj\n"
        + "2 0 obj\n<</Type/Pages/Count 1/Kids[3 0 R]>>\nendobj\n"
        + "3 0 obj\n<</Type/Page/Parent 2 0 R/MediaBox[0 0 9 9]/Resources<</Font<</F1 8 0 R/F2 9 0 R>>/XObject<</X 10 0 R>>>>>>\nendobj\n"
        + "4 0 obj\n<</Type/Metadata/Subtype/XML>>\nstream\n" + Xmp + "\nendstream\nendobj\n"
        + "5 0 obj\n<</N 3>>\nstream\nICC\nendstream\nendobj\n"
        + "6 0 obj\n<</Type/Filespec/F(factur-x.xml)/UF(factur-x.xml)/AFRelationship/Data/EF<</F 7 0 R/UF 7 0 R>>>>\nendobj\n"
        + "7 0 obj\n<</Type/EmbeddedFile/Subtype/text#2Fxml/Params<</ModDate(D:20261201)>>>>\nstream\n" + RulePackStoreTests._MinimumInvoice() + "\nendstream\nendobj\n"
        + "8 0 obj\n<</Type/Font/Subtype/Type3>>\nendobj\n"
        + "9 0 obj\n<</Type/Font/Subtype/Type0/BaseFont/Embedded/DescendantFonts[<</FontDescriptor<</FontFile2 5 0 R>>>>]>>\nendobj\n"
        + "10 0 obj\n<</Type/XObject/Subtype/Form/Resources<</Font<</F3 11 0 R>>>>>>\nstream\nq Q\nendstream\nendobj\n"
        + "11 0 obj\n<</Type/Font/Subtype/TrueType/BaseFont/InForm/FontDescriptor<</FontFile2 5 0 R>>>>\nendobj\n"
        + "trailer\n<</Root 1 0 R/ID[<00><00>]>>\n";

    private static Task<PdfAReport> _Validate(string pdf) =>
        new PdfAValidator(new PdfAValidatorOptions { UseVeraPdf = false }).ValidateAsync(new MemoryStream(Encoding.Latin1.GetBytes(pdf)));

    [TestMethod]
    public async Task UnchangedPdfPasses()
    {
        var report = await _Validate(_Pdf());

        Assert.IsEmpty(report.Findings, string.Join(Environment.NewLine, report.Findings));
        Assert.AreEqual("Valid: PDF/A-3b, veraPDF NotRun, 0 errors, 0 warnings", report.ToString());
    }

    [TestMethod]
    [DataRow("/ID[<00><00>]", "", "PDFA-FILE-ID", FindingSeverity.Error)]
    [DataRow("/Metadata 4 0 R", "", "PDFA-XMP", FindingSeverity.Error)]
    [DataRow("</x:xmpmeta>", "", "PDFA-XMP", FindingSeverity.Error)]
    [DataRow("pdfaid:part='3'", "", "PDFA-ID", FindingSeverity.Error)]
    [DataRow("pdfaid:part='3'", "pdfaid:part='three'", "PDFA-ID", FindingSeverity.Error)]
    [DataRow("pdfaid:part='3'", "pdfaid:part='4'", "PDFA-ID", FindingSeverity.Warning)]
    [DataRow("pdfaid:part='3'", "pdfaid:part='1'", "PDFA-ID", FindingSeverity.Error)]
    [DataRow("pdfaid:conformance='B'", "pdfaid:conformance='X'", "PDFA-ID", FindingSeverity.Error)]
    [DataRow("xmlns:fx='urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#'", "xmlns:fx='urn:other'", "FX-XMP", FindingSeverity.Error)]
    [DataRow("<pdfaSchema:namespaceURI>urn:factur-x", "<pdfaSchema:namespaceURI>urn:other", "FX-XMP-EXTENSION", FindingSeverity.Error)]
    [DataRow("<fx:DocumentType>INVOICE</fx:DocumentType>", "", "FX-XMP-DOCUMENTTYPE", FindingSeverity.Error)]
    [DataRow("<fx:DocumentType>INVOICE", "<fx:DocumentType>ORDER", "FX-XMP-DOCUMENTTYPE", FindingSeverity.Warning)]
    [DataRow("<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>", "", "FX-XMP-FILENAME", FindingSeverity.Error)]
    [DataRow("<fx:DocumentFileName>factur-x.xml", "<fx:DocumentFileName>other.xml", "FX-XMP-FILENAME", FindingSeverity.Error)]
    [DataRow("<fx:Version>1.0</fx:Version>", "", "FX-XMP-VERSION", FindingSeverity.Error)]
    [DataRow("<fx:ConformanceLevel>MINIMUM</fx:ConformanceLevel>", "", "FX-XMP-CONFORMANCE", FindingSeverity.Error)]
    [DataRow("<fx:ConformanceLevel>MINIMUM", "<fx:ConformanceLevel>BASIC", "FX-XMP-CONFORMANCE", FindingSeverity.Error)]
    [DataRow("/S/GTS_PDFA1", "/S/GTS_PDFX", "PDFA-OUTPUTINTENT", FindingSeverity.Warning)]
    [DataRow("/DestOutputProfile 5 0 R", "", "PDFA-OUTPUTINTENT", FindingSeverity.Error)]
    [DataRow("/Names<</EmbeddedFiles", "/Names<</JavaScript<<>>/EmbeddedFiles", "PDFA-JAVASCRIPT", FindingSeverity.Error)]
    [DataRow("/Type/Catalog", "/Type/Catalog/OpenAction<</S/JavaScript>>", "PDFA-JAVASCRIPT", FindingSeverity.Error)]
    [DataRow("/Type/Catalog", "/Type/Catalog/AA<<>>", "PDFA-ACTIONS", FindingSeverity.Error)]
    [DataRow("/BaseFont/InForm/FontDescriptor<</FontFile2 5 0 R>>", "/BaseFont/InForm", "PDFA-FONT", FindingSeverity.Error)]
    [DataRow("/AF[6 0 R]", "", "FX-AF", FindingSeverity.Error)]
    [DataRow("/UF(factur-x.xml)", "", "FX-FILESPEC", FindingSeverity.Error)]
    [DataRow("/AFRelationship/Data", "", "FX-AF-RELATIONSHIP", FindingSeverity.Error)]
    [DataRow("/AFRelationship/Data", "/AFRelationship/Supplement", "FX-AF-RELATIONSHIP", FindingSeverity.Error)]
    [DataRow("/AFRelationship/Data", "/AFRelationship/Alternative", "FX-AF-RELATIONSHIP", FindingSeverity.Warning)]
    [DataRow("/EF<</F 7 0 R/UF 7 0 R>>", "", "FX-EMBEDDED", FindingSeverity.Error)]
    [DataRow("/Subtype/text#2Fxml", "", "FX-EMBEDDED-SUBTYPE", FindingSeverity.Error)]
    [DataRow("/Subtype/text#2Fxml", "/Subtype/text#2Fplain", "FX-EMBEDDED-SUBTYPE", FindingSeverity.Warning)]
    [DataRow("/Params<</ModDate(D:20261201)>>", "", "FX-EMBEDDED-MODDATE", FindingSeverity.Warning)]
    [DataRow("/Names[(factur-x.xml) 6 0 R]", "", "FX-NAMES", FindingSeverity.Warning)]
    [DataRow("</rsm:CrossIndustryInvoice>", "", "FX-EMBEDDED-XML", FindingSeverity.Error)]
    public async Task ChangeIsReported(string original, string changed, string ruleId, FindingSeverity severity)
    {
        var pdf = _Pdf();
        Assert.Contains(original, pdf);

        var report = await _Validate(pdf.Replace(original, changed));

        var finding = report.Findings.Single();
        Assert.AreEqual(ruleId, finding.RuleId, finding.Message);
        Assert.AreEqual(severity, finding.Severity);
        Assert.AreEqual(severity == FindingSeverity.Error ? ValidationStatus.Invalid : ValidationStatus.Valid, report.Status);
    }

    [TestMethod]
    public async Task InvoiceIsFoundByItsExtensionWithoutFileNameInTheMetadata()
    {
        var noXml = _Pdf().Replace("<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>", "").Replace("(factur-x.xml)", "(invoice.txt)");

        var report = await _Validate(noXml);

        Assert.HasCount(2, report.Findings);
        Assert.Contains("invoice.txt", report.Findings[1].Message);
        Assert.IsNull(report.InvoiceFileName);
    }

    [TestMethod]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC")]
    [DataRow("urn:factur-x.eu:1p0:basicwl", "BASIC WL")]
    [DataRow("urn:cen.eu:en16931:2017", "EN 16931")]
    [DataRow("urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "EXTENDED")]
    [DataRow("urn:ferd:CrossIndustryDocument:invoice:1p0:comfort", "COMFORT")]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", "XRECHNUNG")]
    public async Task ConformanceLevelBelongsToTheSpecificationIdentifier(string identifier, string level)
    {
        var pdf = _Pdf().Replace("urn:factur-x.eu:1p0:minimum", identifier);

        var wrong = await _Validate(pdf);
        Assert.AreEqual("FX-XMP-CONFORMANCE", wrong.Errors.Single().RuleId);

        var right = await _Validate(pdf.Replace("<fx:ConformanceLevel>MINIMUM", "<fx:ConformanceLevel>" + level));
        Assert.IsEmpty(right.Errors, string.Join(Environment.NewLine, right.Errors));
    }

    [TestMethod]
    public async Task UnknownConformanceLevelIsReported()
    {
        var report = await _Validate(_Pdf().Replace("<fx:ConformanceLevel>MINIMUM", "<fx:ConformanceLevel>PREMIUM"));
        Assert.Contains(f => f.RuleId == "FX-XMP-CONFORMANCE" && f.Message.Contains("not one of"), report.Errors);
    }

    [TestMethod]
    public async Task DamagedPdfIsReported()
    {
        var report = await _Validate("%PDF-1.7\nnothing");
        Assert.AreEqual("PDF-READ", report.Errors.Single().RuleId);
        Assert.StartsWith("Invalid: no PDF/A identification", report.ToString());
    }
}
