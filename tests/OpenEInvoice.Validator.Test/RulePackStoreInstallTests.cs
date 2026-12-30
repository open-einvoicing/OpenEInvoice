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
using System.Net;

namespace OpenEInvoice.Validator.Test;

/// <summary>
/// Importing and downloading rule packs; the downloads are answered by the test, not by the network
/// </summary>
[TestClass]
public class RulePackStoreInstallTests
{
    private static string _XRechnungZip => Path.Combine(TestSetup.RepositoryRoot, "documentation", "xRechnung", "XRechnung 3.0.2", "xrechnung-3.0.2-validator-configuration-2026-08-31.zip");

    private string _folder = "";

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "install-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    private RulePackStore _Store(long maxFileSize = 64L * 1024 * 1024) => new(Path.Combine(_folder, "rules")) { MaxFileSize = maxFileSize };

    /// <summary>A zip file with the content in a zip file in a zip file, and so on</summary>
    private static byte[] _Nest(byte[] content, int levels)
    {
        for (var i = 0; i < levels; i++)
        {
            using var output = new MemoryStream();
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                zip.CreateEntry("folder/");
                using var entry = zip.CreateEntry("folder/nested.zip").Open();
                entry.Write(content, 0, content.Length);
            }

            content = output.ToArray();
        }

        return content;
    }

    [TestMethod]
    public void ImportsZipFileAndReplacesTheInstalledPack()
    {
        var store = _Store();
        store.Import(RulePackId.XRechnung, _XRechnungZip);
        Assert.IsEmpty(store.Verify(RulePackId.XRechnung));

        File.Delete(Path.Combine(store.GetPackDirectory(RulePackId.XRechnung), "scenarios.xml"));
        Assert.IsFalse(store.IsInstalled(RulePackId.XRechnung));
        Assert.Contains("missing", store.Verify(RulePackId.XRechnung).Single());

        store.Import(RulePackId.XRechnung, _XRechnungZip);
        Assert.IsEmpty(store.Verify(RulePackId.XRechnung));
    }

    [TestMethod]
    public void ImportsNestedZipFilesUpToTheLimit()
    {
        var content = File.ReadAllBytes(_XRechnungZip);
        var store = _Store();

        Assert.ThrowsExactly<RulePackException>(() => store.Import(RulePackId.XRechnung, new MemoryStream(_Nest(content, 3))));
        store.Import(RulePackId.XRechnung, new MemoryStream(_Nest(content, 2)));

        Assert.IsEmpty(store.Verify(RulePackId.XRechnung));
    }

    [TestMethod]
    public void ImportsFolderWithZipFile()
    {
        var source = Path.Combine(_folder, "source");
        Directory.CreateDirectory(source);
        File.Copy(_XRechnungZip, Path.Combine(source, "configuration.zip"));
        File.WriteAllText(Path.Combine(source, "readme.txt"), "not part of the pack");
        var store = _Store();

        store.Import(RulePackId.XRechnung, source);

        Assert.IsEmpty(store.Verify(RulePackId.XRechnung));
    }

    [TestMethod]
    public void ImportRejectsWhatIsNoRulePack()
    {
        var store = _Store();
        var ex = Assert.ThrowsExactly<RulePackException>(() => store.Import(RulePackId.XRechnung, new MemoryStream(new byte[100])));
        Assert.Contains("Not a zip file", ex.Message);
        Assert.ThrowsExactly<FileNotFoundException>(() => store.Import(RulePackId.XRechnung, Path.Combine(_folder, "missing.zip")));
        Assert.ThrowsExactly<RulePackException>(() => _Store(maxFileSize: 10).Import(RulePackId.XRechnung, _XRechnungZip), "every file is larger than allowed");
        Assert.IsFalse(store.IsInstalled(RulePackId.XRechnung));
    }

    [TestMethod]
    public void DirectoryIsRequiredAndCanComeFromTheEnvironment()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new RulePackStore(" "));

        var before = Environment.GetEnvironmentVariable(RulePackStore.DirectoryEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(RulePackStore.DirectoryEnvironmentVariable, _folder);
            Assert.AreEqual(_folder, new RulePackStore().Directory);
            Assert.AreEqual(_folder, new EInvoiceValidator().Store.Directory);
            Environment.SetEnvironmentVariable(RulePackStore.DirectoryEnvironmentVariable, null);
            Assert.EndsWith(Path.Combine("OpenEInvoice", "rules"), RulePackStore.DefaultDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(RulePackStore.DirectoryEnvironmentVariable, before);
        }
    }

    [TestMethod]
    public async Task DownloadIsCheckedAndInstalled()
    {
        using var handler = new Handler(() => new ByteArrayContent(File.ReadAllBytes(_XRechnungZip)));
        using var client = new HttpClient(handler);
        var store = _Store();

        await store.RestoreAsync(RulePackId.XRechnung, client);

        Assert.AreEqual(RulePackCatalog.XRechnung.DownloadUri, handler.Requested);
        Assert.IsEmpty(store.Verify(RulePackId.XRechnung));
    }

    [TestMethod]
    public async Task ChangedDownloadIsRejected()
    {
        var ex = await _RestoreFails(_Store(), () => new ByteArrayContent([1, 2, 3]));
        Assert.Contains("SHA-256", ex.Message);
    }

    [TestMethod]
    public async Task TooLargeDownloadIsRejected()
    {
        var stated = await _RestoreFails(_Store(maxFileSize: 10), () => new ByteArrayContent(new byte[11]));
        Assert.Contains("larger than 10 bytes", stated.Message);

        // without Content-Length the size only shows while reading
        var compressed = new MemoryStream();
        using (var deflate = new DeflateStream(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            await deflate.WriteAsync(new byte[100000], 0, 100000);
        }

        compressed.Position = 0;
        var unstated = await _RestoreFails(_Store(maxFileSize: 10), () => new StreamContent(new DeflateStream(compressed, CompressionMode.Decompress)));
        Assert.Contains("larger than 10 bytes", unstated.Message);
    }

    [TestMethod]
    public async Task FailedDownloadIsReported()
    {
        var ex = await _RestoreFails(_Store(), () => new ByteArrayContent([]), HttpStatusCode.NotFound);
        Assert.IsInstanceOfType<HttpRequestException>(ex.InnerException);
        Assert.Contains("404", ex.Message);
    }

    private static async Task<RulePackException> _RestoreFails(RulePackStore store, Func<HttpContent> content, HttpStatusCode status = HttpStatusCode.OK)
    {
        using var handler = new Handler(content, status);
        using var client = new HttpClient(handler);
        var ex = await Assert.ThrowsExactlyAsync<RulePackException>(() => store.RestoreAsync(RulePackId.XRechnung, client));
        Assert.AreEqual(RulePackId.XRechnung, ex.Pack);
        Assert.IsFalse(store.IsInstalled(RulePackId.XRechnung));
        return ex;
    }

    private sealed class Handler(Func<HttpContent> content, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public Uri? Requested { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = content(), RequestMessage = request });
        }
    }
}
