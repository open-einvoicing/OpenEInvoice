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
/// One valid sample invoice for every output format, for the tests that check all formats the same way
/// </summary>
internal static class FormatSamples
{
    private static readonly Dictionary<ZUGFeRDFormats, (Func<InvoiceDescriptor> Create, Func<InvoiceFormatOptions?>? Options)> _Samples = new()
    {
        [ZUGFeRDFormats.CII] = (InvoiceProvider.CreateInvoice, null),
        [ZUGFeRDFormats.UBL] = (InvoiceProvider.CreateInvoice, null),
        [ZUGFeRDFormats.KsefFa3] = (KsefFa3Tests._CreatePolishInvoice, null),
        [ZUGFeRDFormats.FatturaPA] = (FatturaPATests._CreateItalianInvoice, null),
        [ZUGFeRDFormats.Facturae] = (FacturaeTests._CreateSpanishInvoice, null),
        [ZUGFeRDFormats.Isdoc] = (IsdocTests._CreateCzechInvoice, null),
        [ZUGFeRDFormats.EbInterface] = (EbInterfaceTests._CreateAustrianInvoice, null),
        [ZUGFeRDFormats.Finvoice] = (FinvoiceTests._CreateFinnishInvoice, null),
        [ZUGFeRDFormats.OioUbl] = (OioUblTests._CreateDanishInvoice, null),
        [ZUGFeRDFormats.Cfdi] = (CfdiTests._CreateMexicanInvoice, null),
        [ZUGFeRDFormats.Nfe] = (NfeTests._CreateBrazilianInvoice, null),
        [ZUGFeRDFormats.Nfce] = (NfeTests._CreateConsumerInvoice, null),
        [ZUGFeRDFormats.Dian] = (DianTests._CreateColombianInvoice, null),
        [ZUGFeRDFormats.Zatca] = (ZatcaTests._CreateSaudiInvoice, null),
        [ZUGFeRDFormats.IndiaGst] = (() => IndiaGstTests._CreateIndianInvoice(), null),
        [ZUGFeRDFormats.Eta] = (EtaTests._CreateEgyptianInvoice, null),
        [ZUGFeRDFormats.UblTr] = (UblTrTests._CreateTurkishInvoice, null),
        [ZUGFeRDFormats.MyInvois] = (MyInvoisTests._CreateMalaysianInvoice, null),
        [ZUGFeRDFormats.Sunat] = (SunatTests._CreateFactura, null),
        [ZUGFeRDFormats.JoFotara] = (JoFotaraTests._CreateSalesInvoice, null),
        [ZUGFeRDFormats.MyData] = (MyDataTests._CreateSalesInvoice, null),
        [ZUGFeRDFormats.NavOnlineInvoice] = (NavOnlineInvoiceTests._CreateInvoice, null),
        [ZUGFeRDFormats.SiiDte] = (SiiDteTests._CreateInvoice, null),
        [ZUGFeRDFormats.SriEcuador] = (SriEcuadorTests._CreateInvoice, null),
        [ZUGFeRDFormats.HaciendaCR] = (HaciendaCRTests._CreateInvoice, null),
        [ZUGFeRDFormats.CfeUruguay] = (CfeUruguayTests._CreateInvoice, null),
        [ZUGFeRDFormats.FelGuatemala] = (FelGuatemalaTests._CreateInvoice, null),
        [ZUGFeRDFormats.EcfDominicanRepublic] = (EcfDominicanRepublicTests._CreateInvoice, null),
        [ZUGFeRDFormats.SifenParaguay] = (SifenParaguayTests._CreateInvoice, null),
        [ZUGFeRDFormats.FePanama] = (FePanamaTests._CreateInvoice, null),
        [ZUGFeRDFormats.Nfse] = (NfseTests._CreateInvoice, null),
        [ZUGFeRDFormats.MigTaiwan] = (MigTaiwanTests._CreateInvoice, null),
        [ZUGFeRDFormats.EsfKazakhstan] = (() => EsfTests._CreateInvoice("1001", InvoiceType.Invoice), null),
        [ZUGFeRDFormats.Verifactu] = (() => VerifactuTests._CreateInvoice("A-2026-1", InvoiceType.Invoice), () => InvoiceOptionsBuilder.Create().UseVerifactu(VerifactuTests._Settings()).Build()),
        [ZUGFeRDFormats.TicketBai] = (() => TicketBaiTests._CreateInvoice("TB-2026/1", InvoiceType.Invoice), () => InvoiceOptionsBuilder.Create().UseTicketBai(TicketBaiTests._Settings()).Build()),
        [ZUGFeRDFormats.Eslog] = (() => EslogTests._CreateInvoice("2026-1", InvoiceType.Invoice), null),
        [ZUGFeRDFormats.Teif] = (TeifTests._CreateInvoice, null),
        [ZUGFeRDFormats.ThaiETax] = (() => ThaiETaxTests._Create("IV2026-1", InvoiceType.Invoice), null),
        [ZUGFeRDFormats.Siat] = (SiatTests._CreateInvoice, () => InvoiceOptionsBuilder.Create().UseSiat(SiatTests._Settings(SiatModality.Computerized)).Build()),
        [ZUGFeRDFormats.Edifact] = (EdifactTests._CreateInvoice, () => InvoiceOptionsBuilder.Create().UseEdifact(EdifactTests._Settings()).Build()),
        [ZUGFeRDFormats.Cxml] = (() => CxmlTests._CreateInvoice(), () => InvoiceOptionsBuilder.Create().UseCxml(CxmlTests._Settings()).Build()),
        [ZUGFeRDFormats.CamInvoice] = (CamInvoiceTests._CreateInvoice, null),
        [ZUGFeRDFormats.FbrDi] = (FbrDiTests._CreateInvoice, null),
        [ZUGFeRDFormats.DteSv] = (DteSvTests._CreateInvoice, null),
        [ZUGFeRDFormats.PnUa] = (PnUaTests._CreateInvoice, () => PnUaTests._Options),
        [ZUGFeRDFormats.Dbna] = (DbnaTests._CreateInvoice, null),
        [ZUGFeRDFormats.UpdRu] = (UpdRuTests._CreateInvoice, () => UpdRuTests._Options)
    };


    /// <summary>All formats, for DynamicData. A format without sample fails here, so that new formats get one.</summary>
    internal static IEnumerable<object[]> AllFormats => Enum.GetValues<ZUGFeRDFormats>().Select(format => new object[] { format });


    internal static InvoiceDescriptor Create(ZUGFeRDFormats format) => _Samples[format].Create();


    /// <summary>The sample of the format; the national UBL profiles have rules of their own and need their own sample</summary>
    internal static InvoiceDescriptor Create(ZUGFeRDFormats format, Profile profile) => profile switch
    {
        OpenEInvoice.Profile.CIUSRO => CiusRoTests._CreateRomanianInvoice(),
        OpenEInvoice.Profile.CIUSPT => CiusPtTests._CreatePortugueseInvoice(),
        OpenEInvoice.Profile.SRBDT => SrbdtTests._CreateSerbianInvoice(),
        OpenEInvoice.Profile.HRCIUS => HrCiusTests._CreateCroatianInvoice(),
        OpenEInvoice.Profile.PintAE => PintTests._CreateUaeInvoice(),
        OpenEInvoice.Profile.PintAUNZ => PintTests._CreateGstInvoice(profile),
        _ => Create(format)
    };


    internal static InvoiceFormatOptions? Options(ZUGFeRDFormats format) => _Samples[format].Options?.Invoke();


    /// <summary>UBL is only written for XRechnung, Peppol and the like</summary>
    internal static Profile Profile(ZUGFeRDFormats format) => format == ZUGFeRDFormats.UBL ? OpenEInvoice.Profile.XRechnung : OpenEInvoice.Profile.Comfort;


    internal static byte[] Save(InvoiceDescriptor desc, ZUGFeRDFormats format, InvoiceFormatOptions? options = null)
    {
        using var stream = new MemoryStream();
        desc.Save(stream, ZUGFeRDVersion.Version23, Profile(format), format, options ?? Options(format));
        return stream.ToArray();
    } // !Save()
} // !FormatSamples
