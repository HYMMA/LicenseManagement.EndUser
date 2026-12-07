using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.Xml;
using System.Xml;
using LicenseManagement.EndUser.Registrars;
using LicenseManagement.EndUser.Utilities;
using Microsoft.Win32;
using Xunit;

namespace LicenseManagement.EndUser.Net8.Tests
{
    /// <summary>
    /// Installing a license file by hand - the way out for a computer that can't reach the server.
    ///
    /// NOT hermetic, unlike the rest of this project: the SDK's license folder is the current
    /// user's %LOCALAPPDATA%, and its path pointer lives in the registry, so these write a
    /// throwaway vendor folder and registry key and delete both afterwards.
    ///
    /// Licences are signed here with the fixture key in the server's envelope shape
    /// (enveloped / c14n / RSA-SHA256 / SHA-256, URI ""), for THIS machine's real device id,
    /// so the real verification and computer check run unmodified.
    /// </summary>
    public sealed class LicenseFileImportTests : IDisposable
    {
        private readonly string _vendorId = "VDR_TEST" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        private const string ProductId = "PRD_00000000000000000000FIXTURE";

        private static string Vector(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Vectors", name));

        private PublisherPreferences Preferences() =>
            new PublisherPreferences(_vendorId, ProductId, "PUB_FIXTURE") { PublicKey = Vector("public-key.xml") };

        private static string ThisMachine => ComputerId.Instance.EffectiveMachineId;

        public void Dispose()
        {
            var folder = LicenseFileLocation.GetFolder(_vendorId);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Registry.CurrentUser.OpenSubKey(Constants.RegKey, writable: true)?.DeleteSubKeyTree(_vendorId, throwOnMissingSubKey: false);
            try { Registry.LocalMachine.OpenSubKey(Constants.RegKey, writable: true)?.DeleteSubKeyTree(_vendorId, throwOnMissingSubKey: false); }
            catch (UnauthorizedAccessException) { /* not elevated: nothing was written there either */ }
            catch (System.Security.SecurityException) { }
        }

        // ---------- the way out works ----------

        [Fact]
        public void A_genuine_file_for_this_computer_is_installed_where_the_SDK_reads_it()
        {
            var source = WriteTemp(Sign(ProductId, ThisMachine));

            var result = LicenseFileImporter.Import(Preferences(), source);

            Assert.True(result.Succeeded, result.Message);
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "License-Management.com", _vendorId, ProductId + ".lic");
            Assert.Equal(expected, result.InstalledPath, ignoreCase: true);
            Assert.Equal(File.ReadAllText(source), File.ReadAllText(expected));
        }

        [Fact]
        public void The_folder_users_are_told_to_open_is_the_one_the_SDK_reads()
        {
            // the portal and emails tell users: Win + R, %localappdata%\License-Management.com\{VendorId}
            var told = Environment.ExpandEnvironmentVariables(LicenseFileLocation.GetDisplayFolder(_vendorId));

            Assert.Equal(LicenseFileLocation.GetFolder(_vendorId), told, ignoreCase: true);
        }

        // ---------- a wrong file never displaces a working one ----------

        [Fact]
        public void A_tampered_file_is_refused_and_the_existing_file_is_left_alone()
        {
            var existing = InstallExisting("<existing/>");
            var tampered = Sign(ProductId, ThisMachine).Replace("Fixture Product", "Fixture Prodvct");

            var result = LicenseFileImporter.ImportContent(Preferences(), tampered);

            Assert.Equal(LicenseImportOutcome.SignatureInvalid, result.Outcome);
            Assert.Equal("<existing/>", File.ReadAllText(existing));
        }

        [Fact]
        public void A_file_for_another_product_is_refused()
        {
            var result = LicenseFileImporter.ImportContent(Preferences(), Sign("PRD_00000000000000000000OTHERP", ThisMachine));

            Assert.Equal(LicenseImportOutcome.WrongProduct, result.Outcome);
            Assert.False(File.Exists(LicenseFileLocation.GetFilePath(_vendorId, ProductId)));
        }

        [Fact]
        public void A_file_for_another_computer_is_refused()
        {
            var result = LicenseFileImporter.ImportContent(Preferences(), Sign(ProductId, "SOMEONEELSESDEVICEID000000000000000000000000000000000"));

            Assert.Equal(LicenseImportOutcome.WrongComputer, result.Outcome);
            Assert.False(File.Exists(LicenseFileLocation.GetFilePath(_vendorId, ProductId)));
        }

        [Fact]
        public void A_file_signed_by_another_key_is_refused()
        {
            var prefs = Preferences();
            prefs.PublicKey = Vector("wrong-public-key.xml");

            var result = LicenseFileImporter.ImportContent(prefs, Sign(ProductId, ThisMachine));

            Assert.Equal(LicenseImportOutcome.SignatureInvalid, result.Outcome);
        }

        [Theory]
        [InlineData("")]
        [InlineData("eyJhbGciOiJSUzI1NiJ9.e30.c2ln")]
        [InlineData("<not-a-license>")]
        public void Something_that_is_not_a_license_file_is_refused(string content)
        {
            var result = LicenseFileImporter.ImportContent(Preferences(), content);

            Assert.False(result.Succeeded);
            Assert.False(File.Exists(LicenseFileLocation.GetFilePath(_vendorId, ProductId)));
        }

        // ---------- the right file is the one that is read ----------

        [Fact]
        public void The_current_users_file_wins_over_a_registry_pointer_to_another_profile()
        {
            // the registry pointer is machine-wide but recorded some user's %LOCALAPPDATA% -
            // on real machines it pointed into C:\Users\Default. A file the user put in their
            // own folder must be the one read.
            var elsewhere = WriteTemp("<stale/>");
            MainRegistryKeyInHkcu.TryWriteTo(_vendorId, new KeyValuePair<string, string>(ProductId, elsewhere));
            var mine = InstallExisting("<mine/>");

            var resolved = new LicenseRegister(new LicHandlingContext(Preferences())).ResolveFileName(ProductId);

            Assert.Equal(mine, resolved, ignoreCase: true);
        }

        [Fact]
        public void Writing_goes_to_the_current_users_folder_even_when_a_registry_pointer_exists()
        {
            var elsewhere = WriteTemp("<stale/>");
            MainRegistryKeyInHkcu.TryWriteTo(_vendorId, new KeyValuePair<string, string>(ProductId, elsewhere));

            var result = LicenseFileImporter.ImportContent(Preferences(), Sign(ProductId, ThisMachine));

            Assert.True(result.Succeeded, result.Message);
            Assert.Equal("<stale/>", File.ReadAllText(elsewhere));
            Assert.True(File.Exists(LicenseFileLocation.GetFilePath(_vendorId, ProductId)));
        }

        // ---------- test-mode licences (LiveMode false) are refused unless the vendor opts in ----------

        [Fact]
        public void A_test_mode_file_is_refused_and_the_existing_file_is_left_alone()
        {
            var existing = InstallExisting("<existing/>");

            var result = LicenseFileImporter.ImportContent(Preferences(), Sign(ProductId, ThisMachine, liveMode: false));

            Assert.Equal(LicenseImportOutcome.TestModeLicense, result.Outcome);
            Assert.Equal(Exceptions.TestModeLicenseException.DefaultMessage, result.Message);
            Assert.False(result.License.LiveMode);
            Assert.Equal("<existing/>", File.ReadAllText(existing));
        }

        [Fact]
        public void A_test_mode_file_is_installed_when_the_vendor_opts_in()
        {
            var prefs = Preferences();
            prefs.AllowTestModeLicenses = true;

            var result = LicenseFileImporter.ImportContent(prefs, Sign(ProductId, ThisMachine, liveMode: false));

            Assert.True(result.Succeeded, result.Message);
            Assert.True(File.Exists(LicenseFileLocation.GetFilePath(_vendorId, ProductId)));
        }

        [Fact]
        public void A_file_without_LiveMode_is_live_and_installed()
        {
            var result = LicenseFileImporter.ImportContent(Preferences(), Sign(ProductId, ThisMachine, liveMode: null));

            Assert.True(result.Succeeded, result.Message);
            Assert.True(result.License.LiveMode);
        }

        [Fact]
        public void A_live_file_is_unchanged_by_the_default()
        {
            var result = LicenseFileImporter.ImportContent(Preferences(), Sign(ProductId, ThisMachine, liveMode: true));

            Assert.True(result.Succeeded, result.Message);
            Assert.True(result.License.LiveMode);
        }

        [Theory]
        [InlineData(HandlerStrategy.Install)]
        [InlineData(HandlerStrategy.Launch)]
        public void A_test_mode_license_from_the_server_is_refused_and_never_written(HandlerStrategy strategy)
        {
            // the chain every license runs after its signature: parse -> product -> computer -> ...
            var existing = InstallExisting("<existing/>");
            var context = new LicHandlingContext(Preferences()) { ContextEnvironment = strategy };
            context.SetLicenseData(Sign(ProductId, ThisMachine, liveMode: false), isFromServer: true);

            var e = Assert.Throws<Exceptions.TestModeLicenseException>(
                () => new License.Handlers.LicenseParsingHandler().HandleContext(context));

            Assert.Equal(Exceptions.TestModeLicenseException.DefaultMessage, e.Message);
            Assert.Equal("<existing/>", File.ReadAllText(existing));
        }

        [Fact]
        public void Uninstall_ends_as_success_with_nothing_written_when_the_refetched_license_is_test_mode()
        {
            // the uninstall frees the seat (PATCH 204), then UnregisterReceiptHandler switches the
            // context to Launch and re-fetches; that test-mode license must not fail the uninstall
            var existing = InstallExisting("<existing/>");
            var context = new LicHandlingContext(Preferences()) { ContextEnvironment = HandlerStrategy.UnInstall };
            new License.Handlers.UnregisterReceiptHandler().GetNewLicenseFromServer(context);
            Assert.True(context.SeatFreed);
            Assert.Equal(HandlerStrategy.Launch, context.ContextEnvironment);

            context.SetLicenseData(Sign(ProductId, ThisMachine, liveMode: false), isFromServer: true);
            var succeeded = 0;
            context.OnLicenseHandledSuccessfully += _ => succeeded++;

            new License.Handlers.LicenseParsingHandler().HandleContext(context);

            Assert.Equal(1, succeeded);
            Assert.Equal("<existing/>", File.ReadAllText(existing));
        }

        [Fact]
        public void The_opt_in_is_off_unless_the_vendor_sets_it()
        {
            var prefs = new PublisherPreferences(_vendorId, ProductId, "PUB_FIXTURE");
            var testMode = new Models.LicenseModel { LiveMode = false };

            Assert.False(prefs.AllowTestModeLicenses);
            Assert.True(prefs.RefusesTestMode(testMode));
            Assert.False(prefs.RefusesTestMode(new Models.LicenseModel()));
            prefs.AllowTestModeLicenses = true;
            Assert.False(prefs.RefusesTestMode(testMode));
        }

        // ---------- helpers ----------

        private string InstallExisting(string content)
        {
            var path = LicenseFileLocation.GetFilePath(_vendorId, ProductId);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            return path;
        }

        private string WriteTemp(string content)
        {
            var folder = Path.Combine(LicenseFileLocation.GetFolder(_vendorId), "_src");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".lic");
            File.WriteAllText(path, content);
            return path;
        }

        /// <summary>The fixture licence with product, device id and LiveMode replaced, re-signed like the
        /// server signs. <paramref name="liveMode"/> null removes the LiveMode element (an older file).</summary>
        private static string Sign(string productId, string macAddress, bool? liveMode = true)
        {
            var doc = new XmlDocument { PreserveWhitespace = true };
            doc.LoadXml(Vector("valid-license.xml"));
            var old = doc.GetElementsByTagName("Signature")[0];
            old.ParentNode.RemoveChild(old);
            doc.SelectSingleNode("/License/Product/Id").InnerText = productId;
            doc.SelectSingleNode("/License/Computer/MacAddress").InnerText = macAddress;
            var live = doc.SelectSingleNode("/License/LiveMode");
            if (liveMode is bool lm) live.InnerText = lm ? "true" : "false";
            else live.ParentNode.RemoveChild(live);

            using (var rsa = RSA.Create())
            {
                rsa.FromXmlString(Vector("private-key.xml"));
                var signed = new SignedXml(doc) { SigningKey = rsa };
                signed.SignedInfo.CanonicalizationMethod = SignedXml.XmlDsigC14NTransformUrl;
                signed.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;
                var reference = new Reference { Uri = string.Empty, DigestMethod = SignedXml.XmlDsigSHA256Url };
                reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
                signed.AddReference(reference);
                signed.ComputeSignature();
                doc.DocumentElement.AppendChild(doc.ImportNode(signed.GetXml(), deep: true));
            }
            return doc.OuterXml;
        }
    }
}
