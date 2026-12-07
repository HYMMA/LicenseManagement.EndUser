using System;
using System.Collections.Generic;

namespace LicenseManagement.EndUser
{
    /// <summary>
    /// Event arguments for the BeforeLicensePost event
    /// </summary>
    public class BeforeLicensePostEventArgs : EventArgs
    {
        /// <summary>
        /// The computer MAC address
        /// </summary>
        public string MacAddress { get; }

        /// <summary>
        /// The computer name
        /// </summary>
        public string ComputerName { get; }

        /// <summary>
        /// The product ID
        /// </summary>
        public string ProductId { get; }

        /// <summary>
        /// Metadata to attach to the license. Add key-value pairs here.
        /// </summary>
        /// <remarks>Keys and values are limited to 100 characters each</remarks>
        public Dictionary<string, string> Metadata { get; } = new Dictionary<string, string>();

        public BeforeLicensePostEventArgs(string macAddress, string computerName, string productId)
        {
            MacAddress = macAddress;
            ComputerName = computerName;
            ProductId = productId;
        }
    }

    public class PublisherPreferences
    {
        /// <summary>
        /// Allows you to control how the license file is validated and retrieved from the servers
        /// </summary>
        /// <param name="vendorId">the id provided to you by the server</param>
        /// <param name="productId">the Id of the product</param>
        /// <param name="apiKey">your client api-key, DO NOT USE YOUR MASTER API KEY</param>
        public PublisherPreferences(string vendorId, string productId, string apiKey)
        {
            VendorId = vendorId;
            ProductId = productId;
            ApiKey = apiKey;
        }

        /// <summary>
        /// Event fired before a license is posted to the server.
        /// Use this to attach metadata to the license (e.g., end-user email).
        /// </summary>
        public event EventHandler<BeforeLicensePostEventArgs> BeforeLicensePost;

        /// <summary>
        /// this is the name of the product that will be provided by the assessor , or read from local license file
        /// </summary>
        public string ProductId { get; }

        /// <summary>
        /// the id of the publisher provided to you by Hymma license management system
        /// </summary>
        public string VendorId { get; }

        /// <summary>
        /// public key to use to check the signature of a license
        /// </summary>
        public string PublicKey { get; set; }

        /// <summary>
        /// List of features to include in a license file
        /// </summary>
        public List<string> IncludeFeatures { get; set; }

        /// <summary>
        /// your api key to call api sever
        /// </summary>
        public string  ApiKey { get; }

        /// <summary>
        /// the period of time a license file can be valid, server uses this number to set the <see cref="Models.LicenseModel.Expires"/>
        /// </summary>
        ///<remarks>default is 90 days</remarks>
        public uint ValidDays { get; set; } = 90;

        /// <summary>
        /// Accept licenses issued by the license server's TEST mode (LiveMode false). Default
        /// <c>false</c>: a test-mode license is refused with <see cref="Exceptions.TestModeLicenseException"/>
        /// at launch and install, and by <see cref="LicenseFileImporter"/> (outcome
        /// <see cref="LicenseImportOutcome.TestModeLicense"/>), and is never written to the license folder.
        /// Set it in code in your own TEST builds only (the ones that use a test API key). There is
        /// deliberately no environment variable, file or registry value for it, so a customer cannot
        /// turn it on.
        /// </summary>
        public bool AllowTestModeLicenses { get; set; }

        /// <summary>True when <paramref name="license"/> is a test-mode license these preferences refuse.</summary>
        internal bool RefusesTestMode(Models.LicenseModel license) =>
            license != null && !license.LiveMode && !AllowTestModeLicenses;

        /// <summary>
        /// Invokes the BeforeLicensePost event and returns any metadata provided by the handler
        /// </summary>
        internal Dictionary<string, string> OnBeforeLicensePost(string macAddress, string computerName, string productId)
        {
            var args = new BeforeLicensePostEventArgs(macAddress, computerName, productId);
            BeforeLicensePost?.Invoke(this, args);
            return args.Metadata;
        }

        /// <summary>
        /// Returns a string representation that masks the <see cref="ApiKey"/> (only the last 4 chars are visible).
        /// </summary>
        /// <remarks>
        /// This override exists specifically to prevent reflexive logging in WiX custom actions
        /// (e.g. <c>session.Log("{0}", preferences)</c>) from leaking the full API key into MSI verbose logs.
        /// If you need to log the API key explicitly, do so deliberately and ensure the consumer marks
        /// the property as MsiHidden.
        /// </remarks>
        public override string ToString()
        {
            return $"PublisherPreferences {{ VendorId={VendorId}, ProductId={ProductId}, ValidDays={ValidDays}, ApiKey={MaskApiKey(ApiKey)} }}";
        }

        internal static string MaskApiKey(string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey)) return "(none)";
            if (apiKey.Length <= 4) return new string('*', apiKey.Length);
            return new string('*', apiKey.Length - 4) + apiKey.Substring(apiKey.Length - 4);
        }
    }
}
