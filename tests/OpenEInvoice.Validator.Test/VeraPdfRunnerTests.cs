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

using System.Diagnostics;

namespace OpenEInvoice.Validator.Test;

/// <summary>
/// How veraPDF is found and what happens when it fails; a script takes the place of veraPDF
/// </summary>
[TestClass]
public class VeraPdfRunnerTests
{
    private const string Compliant = "<report><jobs><job><validationReport isCompliant=\"true\" profileName=\"PDF/A-3B\"/></job></jobs></report>";

    private string _folder = "";

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "OpenEInvoice.Validator.Test", "verapdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>A script that prints the report and the error text and ends with the exit code, after waiting if asked to</summary>
    private string _Script(string report, int exitCode = 0, string error = "", bool wait = false)
    {
        File.WriteAllText(Path.Combine(_folder, "report.xml"), report);
        File.WriteAllText(Path.Combine(_folder, "error.txt"), error);
        if (OperatingSystem.IsWindows())
        {
            var windowsScript = Path.Combine(_folder, "verapdf.cmd");
            File.WriteAllText(windowsScript, (wait ? "@ping -n 60 127.0.0.1 >nul\r\n" : "")
                + $"@type \"%~dp0report.xml\"\r\n@type \"%~dp0error.txt\" 1>&2\r\n@exit /b {exitCode}\r\n");
            return windowsScript;
        }

        var script = Path.Combine(_folder, "verapdf");
        File.WriteAllText(script, "#!/bin/sh\n" + (wait ? "sleep 60\n" : "") + $"cat \"$(dirname \"$0\")/report.xml\"\ncat \"$(dirname \"$0\")/error.txt\" >&2\nexit {exitCode}\n");
#if NET
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#endif
        return script;
    }

    private static Task<PdfAReport> _Validate(PdfAValidatorOptions options, CancellationToken cancellationToken = default) =>
        new PdfAValidator(options).ValidateAsync(Path.Combine(TestSetup.RepositoryRoot, "tests", "OpenEInvoice.Pdf.Test", "dummy.pdf"), cancellationToken);

    [TestMethod]
    [DataRow("", 7, "", "could not parse")]
    [DataRow("", 8, "", "encrypted")]
    [DataRow("", 3, "out of\nmemory", "exit code 3: out of memory")]
    [DataRow("no report", 0, "", "could not be read")]
    [DataRow("<report><jobs>", 0, "", "could not be read")]
    [DataRow("<report/>", 0, "", "did not validate the file.")]
    [DataRow("<report><taskException><exceptionMessage>broken file</exceptionMessage></taskException></report>", 1, "", "did not validate the file: broken file")]
    public async Task FailureIsReported(string output, int exitCode, string error, string expected)
    {
        var report = await _Validate(new PdfAValidatorOptions { VeraPdfPath = _Script(output, exitCode, error), RequireVeraPdf = true });

        Assert.AreEqual(VeraPdfOutcome.Failed, report.VeraPdf);
        var finding = report.Errors.Single(f => f.RuleId == "VERAPDF-FAILED");
        Assert.Contains(expected, finding.Message);
    }

    [TestMethod]
    public async Task LongErrorTextIsShortened()
    {
        var report = await _Validate(new PdfAValidatorOptions { VeraPdfPath = _Script("", 2, new string('x', 2000)) });
        Assert.IsLessThan(600, report.Warnings.Single(f => f.RuleId == "VERAPDF-FAILED").Message.Length);
    }

    [TestMethod]
    public async Task VerdictWithoutRulesIsKept()
    {
        var report = await _Validate(new PdfAValidatorOptions { VeraPdfPath = _Script("<report><validationReport isCompliant=\"false\" statement=\"PDF file is not compliant\"/></report>", 1) });

        Assert.AreEqual(VeraPdfOutcome.NotCompliant, report.VeraPdf);
        Assert.AreEqual("PDF file is not compliant", report.Errors.Single(f => f.RuleId == "VERAPDF").Message);
    }

    [TestMethod]
    public async Task ProgramThatCannotBeStartedIsReported()
    {
        var file = Path.Combine(_folder, "verapdf.exe");
        await File.WriteAllTextAsync(file, "not a program");
        var report = await _Validate(new PdfAValidatorOptions { VeraPdfPath = file });
        Assert.Contains("could not be run", report.Warnings.Single(f => f.RuleId == "VERAPDF-FAILED").Message);
    }

    [TestMethod]
    public async Task TimeoutAndCancellationStopTheProcess()
    {
        var script = _Script(Compliant, wait: true);
        var watch = Stopwatch.StartNew();

        var report = await _Validate(new PdfAValidatorOptions { VeraPdfPath = script, VeraPdfTimeout = TimeSpan.FromMilliseconds(500) });
        Assert.Contains("did not finish", report.Warnings.Single(f => f.RuleId == "VERAPDF-FAILED").Message);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        try
        {
            await _Validate(new PdfAValidatorOptions { VeraPdfPath = script }, cancellation.Token);
            Assert.Fail("the validation was not cancelled");
        }
        catch (OperationCanceledException)
        {
            // expected
        }

        Assert.IsLessThan(30, watch.Elapsed.TotalSeconds, "the script would run for a minute");
    }

    [TestMethod]
    public async Task IsFoundByEnvironmentVariableAndPath()
    {
        var script = _Script(Compliant);
        var variable = Environment.GetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable);
        var path = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable, script);
            Assert.AreEqual(VeraPdfOutcome.Compliant, (await _Validate(new PdfAValidatorOptions())).VeraPdf);

            Environment.SetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable, script + "-missing");
            Assert.AreEqual(VeraPdfOutcome.NotRun, (await _Validate(new PdfAValidatorOptions())).VeraPdf);

            Environment.SetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable, null);
            Environment.SetEnvironmentVariable("PATH", _folder + Path.PathSeparator + path);
            Assert.AreEqual(VeraPdfOutcome.Compliant, (await _Validate(new PdfAValidatorOptions())).VeraPdf);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            Environment.SetEnvironmentVariable(PdfAValidatorOptions.VeraPdfEnvironmentVariable, variable);
        }
    }
}
