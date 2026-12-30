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
using System.Globalization;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf.Test;

/// <summary>
/// The parts of a rendered invoice that only appear with optional invoice data
/// </summary>
[TestClass]
public sealed class InvoicePdfRendererDetailTests
{
    private static readonly DateTime _Date = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified);


    private static InvoiceDescriptor _CreateInvoice()
    {
        var d = InvoiceDescriptor.CreateInvoice("R-1", _Date, CurrencyCodes.EUR);
        d.SetSeller("Seller Ltd", "10115", "Berlin", "Street 1", CountryCodes.DE);
        d.SetBuyer("Buyer SARL", "75001", "Paris", "Rue 2", CountryCodes.FR, id: "C-77");
        d.AddTradeLineItem("1", "Item", netUnitPrice: 100m, unitCode: QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 100m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        d.AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(100m, taxBasisAmount: 100m, taxTotalAmount: 19m, grandTotalAmount: 119m, duePayableAmount: 119m);
        return d;
    } // !_CreateInvoice()


    private static string _Render(InvoiceDescriptor invoice, string culture = "en-GB")
    {
        var file = PdfFile.Open(InvoicePdfRenderer.Render(invoice, new InvoiceRenderOptions { Culture = CultureInfo.GetCultureInfo(culture) }));
        // lines are wrapped at spaces
        return string.Join(" ", Enumerable.Range(0, file.GetPages().Count).SelectMany(i => InvoicePdfRendererTests._ExtractText(file, i)));
    } // !_Render()


    private static void _AssertShows(string text, params string[] expected)
    {
        foreach (var value in expected)
        {
            Assert.Contains(value, text);
        }
    } // !_AssertShows()


    [TestMethod]
    public void ShowsReferencesPeriodsAndParties()
    {
        var d = _CreateInvoice();
        d.SetBillingPeriod(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Unspecified));
        d.OrderNo = "PO-1";
        d.OrderDate = new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Unspecified);
        d.ReferenceOrderNo = "Department 5";
        d.SetContractReferencedDocument("CONTRACT-1", null);
        d.SetDeliveryNoteReferenceDocument("DELIVERY-1", new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified));
        d.SetSpecifiedProcuringProject("P-1", "Bridge");
        d.AddInvoiceReferencedDocument("R-0", new DateTime(2026, 9, 9, 0, 0, 0, DateTimeKind.Unspecified));
        d.ShipTo = new Party { Name = "Warehouse", Street = "Dock 3", Postcode = "1010", City = "Wien", Country = CountryCodes.AT };
        d.Payee = new Party { Name = "Factoring Bank" };

        _AssertShows(_Render(d), "01/11/2026 – 30/11/2026", "PO-1 (20/10/2026)", "Department 5", "CONTRACT-1", "DELIVERY-1 (28/11/2026)", "P-1 Bridge",
            "R-0 (09/09/2026)", "Warehouse, Dock 3, 1010 Wien, AT", "Factoring Bank", "C-77", "FR");
    } // !ShowsReferencesPeriodsAndParties()


    [TestMethod]
    public void ShowsLineDetails()
    {
        var d = _CreateInvoice();
        var line = d.GetTradeLineItems()[0];
        line.Description = "Blue, large";
        line.SellerAssignedID = "S-1";
        line.BuyerAssignedID = "B-1";
        line.NetQuantity = 10m;
        line.BillingPeriodStart = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified);
        line.ActualDeliveryDate = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Unspecified);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 100m, 5m, 5m, "Bulk");
        line.AddSpecifiedTradeCharge(CurrencyCodes.EUR, 100m, 2m, "Engraving");
        d.AddTradeLineCommentItem("Only a comment");

        _AssertShows(_Render(d), "Blue, large", "S-1", "B-1", "100.00 / 10", "01/11/2026", "28/11/2026", "Bulk (5 %", "-5.00", "Engraving", "Only a comment");
    } // !ShowsLineDetails()


    [TestMethod]
    public void ShowsAllowancesChargesPrepaidAndRounding()
    {
        var d = _CreateInvoice();
        d.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, 10m, "Loyalty", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        d.AddTradeCharge(null, CurrencyCodes.EUR, 4m, null, TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.FreightService);
        d.AddLogisticsServiceCharge(6m, "Shipping", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        d.TotalPrepaidAmount = 50m;
        d.RoundingAmount = 0.02m;
        d.DuePayableAmount = null;

        _AssertShows(_Render(d), "Loyalty (10 % of 100.00 €)", "-10.00 €", "FreightService", "Shipping", "-50.00 €", "0.02 €", "69.02 €");
    } // !ShowsAllowancesChargesPrepaidAndRounding()


    [TestMethod]
    [DataRow(TaxCategoryCodes.K, null, "Intra-Community supply, exempt from VAT")]
    [DataRow(TaxCategoryCodes.G, "Own words", "Own words")]
    [DataRow(TaxCategoryCodes.O, null, "Not subject to VAT")]
    public void ShowsTheTaxExemptionReason(TaxCategoryCodes category, string? reason, string expected)
    {
        var d = _CreateInvoice();
        d.Taxes.Clear();
        d.AddApplicableTradeTax(100m, 0m, 0m, TaxTypes.VAT, category, exemptionReason: reason);

        _AssertShows(_Render(d), expected);
    } // !ShowsTheTaxExemptionReason()


    [TestMethod]
    public void ShowsDirectDebitAndCard()
    {
        var debit = _CreateInvoice();
        debit.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "MANDATE-1");
        debit.AddDebitorFinancialAccount("DE02120300000000202051", null);
        _AssertShows(_Render(debit), "DE02 1203 0000 0000 2020 51", "MANDATE-1", "DE98ZZZ09999999999");

        var card = _CreateInvoice();
        card.SetPaymentMeansBankCard("1234", "Joe Buyer");
        _AssertShows(_Render(card), "1234, Joe Buyer");

        var account = _CreateInvoice();
        account.PaymentMeans = new PaymentMeans { Information = "By agreement" };
        account.AddCreditorFinancialAccount(null, null, "12345", "10020030", "Old Bank");
        _AssertShows(_Render(account), "By agreement", "12345 10020030, Old Bank");
    } // !ShowsDirectDebitAndCard()


    [TestMethod]
    public void SpellsOutPaymentTermsWithoutDescription()
    {
        var days = _CreateInvoice();
        days.AddTradePaymentTerms(null, null, PaymentTermsType.Skonto, 14, 2m, 100m);
        _AssertShows(_Render(days, "de-DE"), "2 % Skonto (2,00 €) bei Zahlung innerhalb von 14 Tagen");

        var until = _CreateInvoice();
        until.AddTradePaymentTerms(null, null, PaymentTermsType.Skonto, null, 3m, null, 3.57m, new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Unspecified));
        _AssertShows(_Render(until, "de-DE"), "3 % Skonto (3,57 €) bei Zahlung bis 11.12.2026");

        var due = _CreateInvoice();
        due.AddTradePaymentTerms(null, new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));
        _AssertShows(_Render(due, "de-DE"), "Zahlbar bis 31.12.2026");
    } // !SpellsOutPaymentTermsWithoutDescription()


    [TestMethod]
    [DataRow(InvoiceType.CreditNote, "Rechnungskorrektur")]
    [DataRow(InvoiceType.PrepaymentInvoice, "Anzahlungsrechnung")]
    [DataRow(InvoiceType.Invoice, "Rechnung")]
    public void TitleFollowsTheInvoiceType(InvoiceType type, string expected)
    {
        var d = _CreateInvoice();
        d.Type = type;
        Assert.AreEqual(expected + " R-1", PdfFile.Open(InvoicePdfRenderer.Render(d)).Info.GetText("Title"));
    } // !TitleFollowsTheInvoiceType()


    [TestMethod]
    public void RendersAnInvoiceWithoutPartiesAndLines()
    {
        var text = _Render(InvoiceDescriptor.CreateInvoice("R-2", _Date, CurrencyCodes.USD));
        _AssertShows(text, "R-2", "0.00 USD");
    } // !RendersAnInvoiceWithoutPartiesAndLines()


    [TestMethod]
    public void RendersToStreamAndFile()
    {
        var d = _CreateInvoice();
        using var stream = new MemoryStream();
        InvoicePdfRenderer.Render(d, stream);
        var path = Path.Combine(Path.GetTempPath(), "openeinvoice-" + Guid.NewGuid().ToString("N") + ".pdf");
        try
        {
            InvoicePdfRenderer.Render(d, path);
            foreach (var pdf in new[] { stream.ToArray(), File.ReadAllBytes(path) })
            {
                Assert.HasCount(1, PdfFile.Open(pdf).GetPages());
            }
        }
        finally
        {
            File.Delete(path);
        }

        Assert.ThrowsExactly<ArgumentNullException>(() => InvoicePdfRenderer.Render(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => InvoicePdfRenderer.Render(d, (Stream)null!));
    } // !RendersToStreamAndFile()


    [TestMethod]
    public async Task RendersToStreamAsync()
    {
        var d = _CreateInvoice();
        using var stream = new MemoryStream();

        await InvoicePdfRenderer.RenderAsync(d, stream);

        Assert.HasCount(1, PdfFile.Open(stream.ToArray()).GetPages());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => InvoicePdfRenderer.RenderAsync(d, null!));
    } // !RendersToStreamAsync()
}
