using LicenseManagement.EndUser.Models;
using LicenseManagement.EndUser.Registrars;
using LicenseManagement.EndUser.Signature.Handlers;
using System;
using System.IO;

namespace LicenseManagement.EndUser
{
    /// <summary>Result of <see cref="LicenseFileImporter"/>.</summary>
    public enum LicenseImportOutcome
    {
        /// <summary>The file was verified and installed where the SDK reads it.</summary>
        Installed,
        /// <summary>The file is not a license file this SDK can read.</summary>
        NotALicenseFile,
        /// <summary>No public key was configured, so the file could not be verified.</summary>
        NoPublicKey,
        /// <summary>The signature does not verify against the vendor's public key (altered, or another vendor's file).</summary>
        SignatureInvalid,
        /// <summary>The file is for a different product.</summary>
        WrongProduct,
        /// <summary>The file is for a different computer.</summary>
        WrongComputer,
        /// <summary>The file could not be written to the license folder.</summary>
        WriteFailed,
        /// <summary>The file is a test-mode license (LiveMode false) and
        /// <see cref="PublisherPreferences.AllowTestModeLicenses"/> is not set; nothing was written.</summary>
        TestModeLicense
    }

    /// <summary>What happened to an imported file, with a message written for the end user.</summary>
    public sealed class LicenseImportResult
    {
        internal LicenseImportResult(LicenseImportOutcome outcome, string message, string installedPath = null, LicenseModel license = null)
        {
            Outcome = outcome;
            Message = message;
            InstalledPath = installedPath;
            License = license;
        }

        public LicenseImportOutcome Outcome { get; }
        public bool Succeeded => Outcome == LicenseImportOutcome.Installed;
        public string Message { get; }
        /// <summary>Where the file now lives, when <see cref="Succeeded"/>.</summary>
        public string InstalledPath { get; }
        /// <summary>The parsed license, when it could be read.</summary>
        public LicenseModel License { get; }
    }

    /// <summary>
    /// Installs a license file the user obtained OUTSIDE the SDK - downloaded from the vendor's
    /// portal or received by email - for computers that cannot reach the license server
    /// themselves (DNS-filtered or proxy-only networks, air-gapped machines).
    ///
    /// The file is checked exactly as a launch would check it (vendor signature, product, this
    /// computer) BEFORE it replaces anything, so a wrong or tampered file can never displace a
    /// working one. Validity dates and status are left to the normal launch check.
    /// </summary>
    public static class LicenseFileImporter
    {
        /// <summary>Reads, verifies and installs the license file at <paramref name="sourceFilePath"/>.</summary>
        public static LicenseImportResult Import(PublisherPreferences preferences, string sourceFilePath)
        {
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            string content;
            try
            {
                content = File.ReadAllText(sourceFilePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return new LicenseImportResult(LicenseImportOutcome.NotALicenseFile, $"The file could not be read: {e.Message}");
            }
            return ImportContent(preferences, content);
        }

        /// <summary>Verifies and installs a license document already in memory.</summary>
        public static LicenseImportResult ImportContent(PublisherPreferences preferences, string signedLicense)
        {
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));

            var xml = (signedLicense ?? string.Empty).TrimStart('﻿', ' ', '\r', '\n', '\t');
            if (!xml.StartsWith("<", StringComparison.Ordinal))
                return new LicenseImportResult(LicenseImportOutcome.NotALicenseFile, "That isn't a license file. Choose the .lic file you downloaded.");

            if (string.IsNullOrEmpty(preferences.PublicKey))
                return new LicenseImportResult(LicenseImportOutcome.NoPublicKey, "The license file can't be checked because no public key is configured.");

            var context = new LicHandlingContext(preferences);
            context.SetLicenseData(xml, isFromServer: false);

            LicenseModel model;
            try
            {
                if (!new LicenseSignatureValidationHandler().IsSigValid(context))
                    return new LicenseImportResult(LicenseImportOutcome.SignatureInvalid,
                        "This license file wasn't issued for this product's publisher, or it has been changed. Download it again.");
                model = LicenseModel.FromXml(xml);
            }
            catch (Exception e) when (e is System.Xml.XmlException || e is InvalidOperationException)
            {
                return new LicenseImportResult(LicenseImportOutcome.NotALicenseFile, "That isn't a license file. Choose the .lic file you downloaded.");
            }

            if (model?.Product == null || !string.Equals(model.Product.Id, preferences.ProductId, StringComparison.OrdinalIgnoreCase))
                return new LicenseImportResult(LicenseImportOutcome.WrongProduct,
                    $"This license file is for {model?.Product?.Name ?? "another product"}, not this one.", license: model);

            // same rule as ComputerIdValidatorHandler: v2 (MachineGuid) or v1 id both identify this machine
            var inLicense = model.Computer?.MacAddress;
            var thisComputer = string.Equals(ComputerId.Instance.EffectiveMachineId, inLicense, StringComparison.OrdinalIgnoreCase)
                               || string.Equals(ComputerId.Instance.MachineId, inLicense, StringComparison.OrdinalIgnoreCase);
            if (!thisComputer)
                return new LicenseImportResult(LicenseImportOutcome.WrongComputer,
                    $"This license file is for the computer {model.Computer?.Name ?? "another computer"}. Download the file for this computer.", license: model);

            if (preferences.RefusesTestMode(model))
                return new LicenseImportResult(LicenseImportOutcome.TestModeLicense,
                    Exceptions.TestModeLicenseException.DefaultMessage, license: model);

            context.LicenseModel = model;
            if (!new LicenseRegister(context).TryWrite())
                return new LicenseImportResult(LicenseImportOutcome.WriteFailed,
                    $"The license file couldn't be saved to {LicenseFileLocation.GetFolder(preferences.VendorId)}.", license: model);

            var path = LicenseFileLocation.GetFilePath(preferences.VendorId, preferences.ProductId);
            LicenseHandlingOptions.Logger.Log(Diagnostics.LicenseLogLevel.Information, $"License file imported for {preferences.ProductId} to {path}");
            return new LicenseImportResult(LicenseImportOutcome.Installed, "License file installed.", path, model);
        }
    }
}
