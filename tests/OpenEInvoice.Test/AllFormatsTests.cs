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
namespace OpenEInvoice.Test;

/// <summary>
/// Behaviour every output format has in common: detection, loading, and what happens with missing or additional data
/// </summary>
[TestClass]
public class AllFormatsTests : TestBase
{
    private static readonly DateTime _Date = new(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified);


    /// <summary>Data an invoice may lack. A format may write the invoice anyway or reject it with a message, but never fail otherwise.</summary>
    private static readonly Dictionary<string, Action<InvoiceDescriptor>> _Missing = new()
    {
        ["invoice number"] = d => d.InvoiceNo = null,
        ["invoice date"] = d => d.InvoiceDate = null,
        ["seller"] = d => d.Seller = null,
        ["seller name"] = d => d.Seller!.Name = null,
        ["seller country"] = d => d.Seller!.Country = null,
        ["seller address"] = d => d.Seller = new Party { Name = d.Seller!.Name, Country = d.Seller.Country },
        ["seller tax numbers"] = d => d.SellerTaxRegistration.Clear(),
        ["seller contact"] = d => d.SellerContact = null,
        ["buyer"] = d => d.Buyer = null,
        ["buyer name"] = d => { if (d.Buyer != null) { d.Buyer.Name = null; } },
        ["buyer country"] = d => { if (d.Buyer != null) { d.Buyer.Country = null; } },
        ["buyer address"] = d => d.Buyer = new Party { Name = "Buyer", Country = d.Buyer?.Country },
        ["buyer tax numbers"] = d => d.BuyerTaxRegistration.Clear(),
        ["lines"] = d => d.TradeLineItems.Clear(),
        ["line name"] = d => d.TradeLineItems[0].Name = null,
        ["line unit"] = d => d.TradeLineItems[0].UnitCode = null,
        ["line quantity"] = d => d.TradeLineItems[0].BilledQuantity = 0m,
        ["line total"] = d => d.TradeLineItems[0].LineTotalAmount = null,
        ["line tax category"] = d => d.TradeLineItems[0].TaxCategoryCode = null,
        ["line classifications"] = d => d.TradeLineItems[0].DesignatedProductClassifications.Clear(),
        ["tax breakdown"] = d => d.Taxes.Clear(),
        ["tax category"] = d => { foreach (var tax in d.Taxes) { tax.CategoryCode = null; } },
        ["totals"] = d =>
        {
            d.LineTotalAmount = null;
            d.TaxBasisAmount = null;
            d.TaxTotalAmount = null;
            d.GrandTotalAmount = null;
            d.DuePayableAmount = null;
        },
        ["payment means"] = d => d.PaymentMeans = null,
        ["bank account"] = d => d.CreditorBankAccounts.Clear(),
        ["payment terms"] = d => d.ClearTradePaymentTerms()
    };


    /// <summary>Data an invoice may carry in addition. A format writes it, leaves it out or rejects it with a message.</summary>
    private static readonly Dictionary<string, Action<InvoiceDescriptor>> _Additional = new()
    {
        ["notes"] = d =>
        {
            d.AddNote("First note & <markup>");
            d.AddNote("Second note", SubjectCodes.AAI);
            d.AddNote(new string('x', 1200));
        },
        ["credit note without reference"] = d => d.Type = InvoiceType.CreditNote,
        ["credit note"] = d =>
        {
            d.Type = InvoiceType.CreditNote;
            d.AddInvoiceReferencedDocument("1", _Date.AddDays(-10));
        },
        ["corrected invoice"] = d =>
        {
            d.Type = InvoiceType.Correction;
            d.AddInvoiceReferencedDocument("1", _Date.AddDays(-10));
        },
        ["debit note"] = d =>
        {
            d.Type = InvoiceType.DebitNote;
            d.AddInvoiceReferencedDocument("1", _Date.AddDays(-10));
        },
        ["self-billed invoice"] = d => d.Type = InvoiceType.SelfBilledInvoice,
        ["prepayment invoice"] = d => d.Type = InvoiceType.PrepaymentInvoice,
        ["references"] = d =>
        {
            d.OrderNo = "PO-1";
            d.OrderDate = _Date.AddDays(-20);
            d.ReferenceOrderNo = "REF-1";
            d.SetContractReferencedDocument("CONTRACT-1", _Date.AddDays(-30));
            d.SetDespatchAdviceReferencedDocument("DESPATCH-1", _Date.AddDays(-3));
            d.SetDeliveryNoteReferenceDocument("DELIVERY-1", _Date.AddDays(-3));
            d.SetReceivingAdviceReferencedDocument("RECEIPT-1", _Date.AddDays(-2));
            d.SetSpecifiedProcuringProject("PROJECT-1", "Project");
            d.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = "SO-1", IssueDateTime = _Date.AddDays(-19) };
        },
        ["attachment"] = d =>
        {
            d.AddAdditionalReferencedDocument("ATTACHMENT-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, _Date, "Details", attachmentBinaryObject: [1, 2, 3], filename: "details.pdf");
            d.AddAdditionalReferencedDocument("OBJECT-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, referenceTypeCode: ReferenceTypeCodes.AAA);
        },
        ["periods"] = d =>
        {
            d.SetBillingPeriod(_Date.AddDays(-14), _Date);
            d.ActualDeliveryDate = _Date;
            d.TradeLineItems[0].BillingPeriodStart = _Date.AddDays(-14);
            d.TradeLineItems[0].BillingPeriodEnd = _Date;
        },
        ["parties"] = d =>
        {
            var country = d.Seller?.Country;
            d.ShipTo = new Party { Name = "Ship to", ID = new GlobalID(null, "ST-1"), Street = "Dock 1", AddressLine3 = "Gate 2", Postcode = "12345", City = "City", Country = country };
            d.Payee = new Party { Name = "Payee", ID = new GlobalID(null, "PAYEE-1"), SpecifiedLegalOrganization = new LegalOrganization { ID = new GlobalID(null, "123"), TradingBusinessName = "Payee trading" } };
            d.Invoicee = new Party { Name = "Invoicee", Street = "Street 1", Postcode = "12345", City = "City", Country = country };
            d.SellerTaxRepresentative = new Party { Name = "Tax representative", Street = "Street 2", Postcode = "12345", City = "City", Country = country };
            d.AddSellerTaxRepresentativeTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        },
        ["party details"] = d =>
        {
            foreach (var party in new[] { d.Seller!, d.Buyer ??= new Party { Name = "Buyer", Country = d.Seller!.Country } })
            {
                party.AddressLine3 = "Building 3";
                party.ContactName = "Reception";
                party.CountrySubdivisionName ??= "Region";
                party.Description = "Description";
                party.SpecifiedLegalOrganization ??= new LegalOrganization { ID = new GlobalID(null, "12345678") };
                party.SpecifiedLegalOrganization.TradingBusinessName = "Trading name";
            }
            d.SetSellerContact("Jane Seller", "Sales", "sales@example.com", "+49 30 1234", "+49 30 1235");
            d.SetBuyerContact("Joe Buyer", "Purchasing", "purchasing@example.com", "+49 40 1234", "+49 40 1235");
        },
        ["global party ids"] = d =>
        {
            d.Seller!.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452");
            d.Buyer ??= new Party { Name = "Buyer", Country = d.Seller.Country };
            d.Buyer.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001987658");
        },
        ["document allowance and charge"] = d =>
        {
            var tax = d.TradeLineItems[0];
            d.AddTradeAllowance(100m, d.Currency, 5m, 5m, "Discount", TaxTypes.VAT, tax.TaxCategoryCode ?? TaxCategoryCodes.S, tax.TaxPercent, AllowanceReasonCodes.Discount);
            d.AddTradeCharge(100m, d.Currency, 7m, 7m, "Freight", TaxTypes.VAT, tax.TaxCategoryCode ?? TaxCategoryCodes.S, tax.TaxPercent, ChargeReasonCodes.FreightService);
        },
        ["logistics charge"] = d => d.AddLogisticsServiceCharge(4m, "Shipping", TaxTypes.VAT, d.TradeLineItems[0].TaxCategoryCode ?? TaxCategoryCodes.S, d.TradeLineItems[0].TaxPercent),
        ["line allowances and charges"] = d =>
        {
            var line = d.TradeLineItems[0];
            line.AddSpecifiedTradeAllowance(d.Currency, 100m, 5m, 5m, "Line discount", AllowanceReasonCodes.Discount);
            line.AddSpecifiedTradeAllowance(d.Currency, 100m, 1m, "Second discount");
            line.AddSpecifiedTradeCharge(d.Currency, 100m, 2m, 2m, "Line charge", ChargeReasonCodes.FreightService);
        },
        ["line details"] = d =>
        {
            var line = d.TradeLineItems[0];
            line.Description = "A longer description of the item";
            line.SellerAssignedID = "S-1";
            line.BuyerAssignedID = "B-1";
            line.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235");
            line.GrossUnitPrice = line.NetUnitPrice;
            line.NetQuantity = 1m;
            line.OriginTradeCountry = CountryCodes.DE;
            line.ActualDeliveryDate = _Date;
            line.SetOrderReferencedDocument("PO-1", _Date.AddDays(-20), "10");
            line.SetDeliveryNoteReferencedDocument("DELIVERY-1", _Date.AddDays(-3), "20");
            line.SetContractReferencedDocument("CONTRACT-1", _Date.AddDays(-30));
            line.AddApplicableProductCharacteristic("Colour", "red");
        },
        ["comment line"] = d => d.AddTradeLineCommentItem("Only a comment"),
        ["reverse charge"] = d => _SetCategory(d, TaxCategoryCodes.AE, "Reverse charge", TaxExemptionReasonCodes.VATEX_EU_AE),
        ["exempt"] = d => _SetCategory(d, TaxCategoryCodes.E, "Exempt", TaxExemptionReasonCodes.VATEX_EU_132),
        ["export"] = d => _SetCategory(d, TaxCategoryCodes.G, "Export", TaxExemptionReasonCodes.VATEX_EU_G),
        ["intra-community supply"] = d => _SetCategory(d, TaxCategoryCodes.K, "Intra-community supply", TaxExemptionReasonCodes.VATEX_EU_IC),
        ["zero rated"] = d => _SetCategory(d, TaxCategoryCodes.Z, null, null),
        ["not subject to VAT"] = d => _SetCategory(d, TaxCategoryCodes.O, "Not subject to VAT", TaxExemptionReasonCodes.VATEX_EU_O),
        ["credit transfer"] = d =>
        {
            d.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, "Transfer");
            d.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001", bankName: "Bank", name: "Seller");
            d.PaymentReference = "PAYMENT-1";
        },
        ["direct debit"] = d =>
        {
            d.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "MANDATE-1", "Direct debit");
            d.AddDebitorFinancialAccount("DE02120300000000202051", "BYLADEM1001", name: "Buyer");
        },
        ["card"] = d => d.SetPaymentMeansBankCard("1234", "Joe Buyer", "Card"),
        ["cash"] = d => d.SetPaymentMeans(PaymentMeansTypeCodes.InCash),
        ["cheque"] = d => d.SetPaymentMeans(PaymentMeansTypeCodes.Cheque),
        ["due date and cash discount"] = d =>
        {
            d.ClearTradePaymentTerms();
            d.AddTradePaymentTerms("Net 30 days", _Date.AddDays(30));
            d.AddTradePaymentTerms("2 % within 10 days", null, PaymentTermsType.Skonto, 10, 2m, 100m, 2m, _Date.AddDays(10));
        },
        ["prepaid and rounding"] = d =>
        {
            d.TotalPrepaidAmount = 10m;
            d.RoundingAmount = 0.01m;
            d.DuePayableAmount = (d.GrandTotalAmount ?? 0m) - 9.99m;
        },
        ["foreign currency"] = d =>
        {
            d.TaxCurrency = d.Currency;
            d.Currency = d.Currency == CurrencyCodes.USD ? CurrencyCodes.EUR : CurrencyCodes.USD;
            d.TaxExchangeRate = 1.25m;
        }
    };


    private static void _SetCategory(InvoiceDescriptor d, TaxCategoryCodes category, string? reason, TaxExemptionReasonCodes? code)
    {
        foreach (var line in d.TradeLineItems)
        {
            line.TaxCategoryCode = category;
            line.TaxPercent = 0m;
            line.TaxExemptionReason = reason;
            line.TaxExemptionReasonCode = code;
        }
        foreach (var item in d.TradeAllowanceCharges.Where(c => c.Tax != null))
        {
            item.Tax.CategoryCode = category;
            item.Tax.Percent = 0m;
        }
        var basis = d.TaxBasisAmount ?? d.TradeLineItems.Sum(l => l.LineTotalAmount ?? 0m);
        d.Taxes.Clear();
        d.AddApplicableTradeTax(basis, 0m, 0m, TaxTypes.VAT, category, exemptionReasonCode: code, exemptionReason: reason);
        d.TaxTotalAmount = 0m;
        d.GrandTotalAmount = basis;
        d.DuePayableAmount = basis;
    } // !_SetCategory()


    [TestMethod]
    [DynamicData(nameof(FormatSamples.AllFormats), typeof(FormatSamples))]
    public void IsDetectedAndLoadedFromStreamAndFile(ZUGFeRDFormats format)
    {
        var desc = FormatSamples.Create(format);
        var path = Path.Combine(Path.GetTempPath(), "openeinvoice-" + Guid.NewGuid().ToString("N"));
        try
        {
            desc.Save(path, ZUGFeRDVersion.Version23, FormatSamples.Profile(format), format, FormatSamples.Options(format));

            var fromFile = InvoiceDescriptor.Load(path);
            using var stream = File.OpenRead(path);
            var fromStream = InvoiceDescriptor.Load(stream);
            stream.Position = 0;

            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(path));
            Assert.AreEqual(ZUGFeRDVersion.Version23, InvoiceDescriptor.GetVersion(stream));
            foreach (var loaded in new[] { fromFile, fromStream })
            {
                Assert.AreEqual(_WritesSellerName(format) ? desc.Seller.Name : null, loaded.Seller.Name);
                Assert.AreEqual(desc.InvoiceDate!.Value.Date, loaded.InvoiceDate!.Value.Date);
                Assert.AreEqual(desc.Currency, loaded.Currency);
                // some formats write document level charges as lines
                Assert.IsGreaterThanOrEqualTo(desc.TradeLineItems.Count, loaded.TradeLineItems.Count);
            }
            Assert.AreEqual(fromStream.InvoiceNo, fromFile.InvoiceNo);
            Assert.HasCount(fromStream.TradeLineItems.Count, fromFile.TradeLineItems);
        }
        finally
        {
            File.Delete(path);
        }
    } // !IsDetectedAndLoadedFromStreamAndFile()


    [TestMethod]
    [DynamicData(nameof(FormatSamples.AllFormats), typeof(FormatSamples))]
    public void MissingDataIsWrittenOrRejectedWithMessage(ZUGFeRDFormats format) => _AssertWrittenOrRejected(format, ZUGFeRDVersion.Version23, FormatSamples.Profile(format), _Missing);


    [TestMethod]
    [DynamicData(nameof(FormatSamples.AllFormats), typeof(FormatSamples))]
    public void AdditionalDataIsWrittenOrRejectedWithMessage(ZUGFeRDFormats format) => _AssertWrittenOrRejected(format, ZUGFeRDVersion.Version23, FormatSamples.Profile(format), _Additional);


    /// <summary>The CII versions with their profiles, and the profiles written as UBL</summary>
    private static IEnumerable<object[]> _VersionsAndProfiles =>
    [
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version1, Profile.Basic],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version1, Profile.Comfort],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version1, Profile.Extended],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20, Profile.Minimum],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20, Profile.BasicWL],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20, Profile.Basic],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20, Profile.Comfort],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20, Profile.Extended],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.Minimum],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.BasicWL],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.Basic],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.Extended],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.XRechnung],
        [ZUGFeRDFormats.CII, ZUGFeRDVersion.Version23, Profile.XRechnung1],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.Peppol],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.NLCIUS],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.CIUSRO],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.CIUSPT],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.SRBDT],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.HRCIUS],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.PintAUNZ],
        [ZUGFeRDFormats.UBL, ZUGFeRDVersion.Version23, Profile.PintAE]
    ];


    [TestMethod]
    [DynamicData(nameof(_VersionsAndProfiles))]
    public void EveryProfileWritesOrRejectsWithMessage(ZUGFeRDFormats format, ZUGFeRDVersion version, Profile profile)
    {
        _AssertWrittenOrRejected(format, version, profile, _Missing);
        _AssertWrittenOrRejected(format, version, profile, _Additional);
    } // !EveryProfileWritesOrRejectsWithMessage()


    /// <summary>
    /// Applies every change to a new sample. What is written must load again; a rejection must be one of the documented exceptions with a message.
    /// </summary>
    private static void _AssertWrittenOrRejected(ZUGFeRDFormats format, ZUGFeRDVersion version, Profile profile, Dictionary<string, Action<InvoiceDescriptor>> changes)
    {
        var problems = new List<string>();
        // the unchanged sample has to be valid, so that every rejection is caused by the change
        FormatSamples.Create(format, profile).Save(new MemoryStream(), version, profile, format, FormatSamples.Options(format));
        foreach (var (name, change) in changes)
        {
            var desc = FormatSamples.Create(format, profile);
            change(desc);
            byte[] data;
            try
            {
                using var stream = new MemoryStream();
                desc.Save(stream, version, profile, format, FormatSamples.Options(format));
                data = stream.ToArray();
            }
            catch (Exception ex) when (ex is MissingDataException or UnsupportedException && !string.IsNullOrWhiteSpace(ex.Message))
            {
                continue;
            }
            catch (Exception ex)
            {
                problems.Add($"{name}: saving failed with {ex.GetType().Name}: {ex.Message} {_Origin(ex)}");
                continue;
            }

            try
            {
                var loaded = InvoiceDescriptor.Load(new MemoryStream(data));
                if (loaded.InvoiceDate?.Date != desc.InvoiceDate?.Date)
                {
                    problems.Add($"{name}: the invoice date {desc.InvoiceDate} was read as {loaded.InvoiceDate}");
                }
            }
            catch (Exception ex)
            {
                problems.Add($"{name}: loading failed with {ex.GetType().Name}: {ex.Message} {_Origin(ex)}");
            }
        }

        Assert.IsEmpty(problems, Environment.NewLine + string.Join(Environment.NewLine, problems));
    } // !_AssertWrittenOrRejected()


    /// <summary>myDATA and the DPS of NFS-e identify the seller by its tax number only</summary>
    private static bool _WritesSellerName(ZUGFeRDFormats format) => format is not (ZUGFeRDFormats.MyData or ZUGFeRDFormats.Nfse);


    private static string? _Origin(Exception ex) => ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("OpenEInvoice."))?.Trim();


    [TestMethod]
    [DynamicData(nameof(FormatSamples.AllFormats), typeof(FormatSamples))]
    public void ReadOnlyStreamIsRejected(ZUGFeRDFormats format)
    {
        using var stream = new MemoryStream(new byte[16], writable: false);
        Assert.ThrowsExactly<IllegalStreamException>(() =>
            FormatSamples.Create(format).Save(stream, ZUGFeRDVersion.Version23, FormatSamples.Profile(format), format, FormatSamples.Options(format)));
    } // !ReadOnlyStreamIsRejected()


    [TestMethod]
    [DynamicData(nameof(FormatSamples.AllFormats), typeof(FormatSamples))]
    public void HeaderCommentsKeepTheInvoiceReadable(ZUGFeRDFormats format)
    {
        var desc = FormatSamples.Create(format);
        var options = FormatSamples.Options(format) ?? new InvoiceFormatOptions();
        options.IncludeXmlComments = true;
        options.XmlHeaderComments = ["Written by a test", ""];

        var data = FormatSamples.Save(desc, format, options);

        var loaded = InvoiceDescriptor.Load(new MemoryStream(data));
        Assert.AreEqual(_WritesSellerName(format) ? desc.Seller.Name : null, loaded.Seller.Name);
        Assert.AreEqual(desc.InvoiceDate!.Value.Date, loaded.InvoiceDate!.Value.Date);
    } // !HeaderCommentsKeepTheInvoiceReadable()


    [TestMethod]
    public void FailedSaveDoesNotLockTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "openeinvoice-" + Guid.NewGuid().ToString("N"));
        try
        {
            // UBL is not written with the profile Comfort, which only shows when the file is already open
            Assert.ThrowsExactly<UnsupportedException>(() => InvoiceProvider.CreateInvoice().Save(path, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.UBL));

            using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            Assert.IsTrue(stream.CanWrite);
        }
        finally
        {
            File.Delete(path);
        }
    } // !FailedSaveDoesNotLockTheFile()
} // !AllFormatsTests
