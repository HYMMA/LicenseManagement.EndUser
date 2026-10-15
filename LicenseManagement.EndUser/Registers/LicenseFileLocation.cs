using LicenseManagement.EndUser.Utilities;
using System;
using System.IO;

namespace LicenseManagement.EndUser
{
    /// <summary>
    /// Where this SDK keeps license files: <c>%LOCALAPPDATA%\License-Management.com\{VendorId}\{ProductId}.lic</c>.
    /// Public so a host UI can show the same folder the license server's portal and emails name,
    /// e.g. when the user has to install a file by hand.
    /// </summary>
    public static class LicenseFileLocation
    {
        /// <summary>The root every vendor folder lives under, for the current user.</summary>
        public static string RootFolder => Constants.DefaultLicFileRootDir;

        /// <summary>The current user's folder for this vendor's license files (fully expanded).</summary>
        public static string GetFolder(string vendorId) =>
            Path.Combine(RootFolder, PathHelper.RemoveInvalidFileNameChars(vendorId ?? string.Empty));

        /// <summary>The folder as users are told to type it (Win + R), environment variable unexpanded.</summary>
        public static string GetDisplayFolder(string vendorId) =>
            @"%localappdata%\License-Management.com\" + PathHelper.RemoveInvalidFileNameChars(vendorId ?? string.Empty);

        /// <summary>The file the SDK reads and writes for this product, in the current user's folder.</summary>
        public static string GetFilePath(string vendorId, string productId)
        {
            var combined = Path.Combine(GetFolder(vendorId), PathHelper.RemoveInvalidFileNameChars(productId ?? string.Empty) + ".lic");

            // Defence in depth: even though RemoveInvalidFileNameChars strips most dangerous chars,
            // verify the resolved path stays inside the root. A malicious ProductId of e.g.
            // "..\..\Windows\System32\anything" must NOT escape it.
            var fullCombined = Path.GetFullPath(combined);
            var fullRoot = Path.GetFullPath(RootFolder);
            if (!fullCombined.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Resolved license file path escapes the configured root directory.");
            return fullCombined;
        }
    }
}
