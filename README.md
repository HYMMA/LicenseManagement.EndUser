# LicenseManagement.EndUser

[![Build and Test](https://github.com/HYMMA/LicenseManagement.EndUser/actions/workflows/build.yml/badge.svg)](https://github.com/HYMMA/LicenseManagement.EndUser/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/LicenseManagement.EndUser.svg)](https://www.nuget.org/packages/LicenseManagement.EndUser)
[![NuGet Downloads](https://img.shields.io/nuget/dt/LicenseManagement.EndUser.svg)](https://www.nuget.org/packages/LicenseManagement.EndUser)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

End-user SDK for [license-management.com](https://license-management.com) - A license management platform for software vendors.

This library is designed for **client-side applications** (desktop apps, plugins, add-ins) to validate licenses, handle trials, and manage activations.

> [!IMPORTANT]
> **Account Required**: This library requires a publisher account at [license-management.com](https://license-management.com).
>
> **Free with Dev Subscription**: A developer subscription is available at no cost, which provides full access to all features for development and testing purposes.

## Features

- **License Validation** - Validate licenses at application launch
- **Trial Management** - Automatic trial period handling with anti-tampering
- **Installation Handling** - Register computers during application install
- **Uninstall Support** - Properly unregister computers to free seats
- **Offline Support** - License validation works offline after initial activation
- **Digital Signatures** - RSA signature verification for license files
- **Time Sync Detection** - Detects system clock tampering
- **Hardware Identification** - Secure device fingerprinting

## Installation

```bash
dotnet add package LicenseManagement.EndUser
```

Or via NuGet Package Manager:
```
Install-Package LicenseManagement.EndUser
```

> [!WARNING]
> **Breaking Change in v2.0.0**: The package has been renamed from `Hymma.Lm.EndUser` to `LicenseManagement.EndUser`. See the [Migration Guide](#migrating-from-v1x) below.

## Quick Start

### 1. Configure Publisher Preferences

```csharp
using LicenseManagement.EndUser;

var preferences = new PublisherPreferences
{
    VendorId = "VDR_01ABC...",      // Your vendor ID
    ProductId = "PRD_01XYZ...",     // Your product ID
    ApiKey = "your-client-api-key", // Client API key (NOT master key)
    PublicKey = "<RSAKeyValue>...</RSAKeyValue>", // For signature verification
    ValidDays = 90                  // License cache validity
};
```

#### Test-mode licenses (4.0.0)

Licenses issued by the server's test mode (a test API key) carry `LiveMode` false and are
**refused by default** (`TestModeLicenseException`; `LicenseImportOutcome.TestModeLicense` for a
file import), and never written to disk. In your own test builds only, opt in in code:

```csharp
#if TEST_BUILD
preferences.AllowTestModeLicenses = true;
#endif
```

There is no environment variable, file or registry value for it, so a customer cannot turn it on.
After upgrading to 4.0.0, test flows that use a test API key need this line.

> The trial period is controlled by the server and embedded in the license file as `TrialEndDate`. If a trial is extended in the dashboard, the updated `TrialEndDate` will be reflected after the client refreshes the license file.

### 2. Handle License at Installation

```csharp
// During MSI/Setup installation
var context = new LicHandlingContext(preferences);

var installHandler = new LicenseHandlingInstall(
    context,
    onSuccess: (ctx) => {
        Console.WriteLine("License installed successfully!");
    }
);

await installHandler.HandleLicenseAsync();
```

### 3. Validate License at Launch

```csharp
// At application startup
var context = new LicHandlingContext(preferences);

var launchHandler = new LicenseHandlingLaunch(
    context,
    onLicenseHandledSuccessfully: (license) => {
        Console.WriteLine($"License valid until: {license.Expires}");
    },
    onCustomerMustEnterProductKey: () => {
        // Show product key entry dialog
        return GetProductKeyFromUser();
    },
    onTrialValidated: () => {
        Console.WriteLine("Trial period active");
        return null;
    },
    onTrialEnded: (prefs) => {
        // Show trial expired message
        MessageBox.Show("Your trial has expired. Please purchase a license.");
    },
    onLicFileNotFound: (ctx) => {
        // License file missing - may need reinstall
    }
);

await launchHandler.HandleLicenseAsync();
```

### 4. Handle Uninstallation

```csharp
// During uninstall to free up the license seat
var context = new LicHandlingContext(preferences);

var uninstallHandler = new LicenseHandlingUninstall(
    context,
    onSuccess: (ctx) => {
        Console.WriteLine("Computer unregistered successfully");
    }
);

await uninstallHandler.HandleLicenseAsync();
```

## License States

| State | Description |
|-------|-------------|
| `Valid` | Active paid subscription |
| `ValidTrial` | Within trial period |
| `InValidTrial` | Trial period expired |
| `Expired` | License has expired |
| `ReceiptExpired` | Subscription ended |
| `ReceiptUnregistered` | Computer unregistered from receipt |

## Events

The `LicHandlingContext` provides events for handling license state changes:

```csharp
context.OnCustomerMustEnterProductKey += () => { /* Show key entry UI */ };
context.OnTrialValidated += () => { /* Trial is active */ };
context.OnLicenseFileNotFound += () => { /* Handle missing license */ };
context.OnTrialEnded += () => { /* Trial expired */ };
context.OnLicenseHandledSuccessfully += () => { /* Success */ };
```

## Custom Metadata

Attach custom metadata to licenses during installation:

```csharp
preferences.BeforeLicensePost += (sender, args) => {
    args.Metadata["CustomerName"] = "John Doe";
    args.Metadata["OrderId"] = "ORD-12345";
};
```

## Storage Locations

- **Computer ID**: Windows Registry (`HKLM\Software\Hymma\LicenseManagement`)
- **License File**: `%LocalAppData%\License-Management.com\{VendorId}\{ProductName}.lic`

## Exception Handling

```csharp
try
{
    await launchHandler.HandleLicenseAsync();
}
catch (ComputerOfflineException)
{
    // No internet - but offline validation may still work
}
catch (CouldNotReadLicenseFromDiskException)
{
    // License file corrupted or missing
}
catch (LicenseExpiredException)
{
    // License has expired
}
catch (ReceiptExpiredException)
{
    // Subscription ended
}
catch (TestModeLicenseException ex)
{
    // A test-mode (sandbox) license in a build without AllowTestModeLicenses
    Console.WriteLine(ex.Message);
}
catch (ApiException ex)
{
    // API communication error
    Console.WriteLine($"API Error: {ex.StatusCode}");
}
```

## Requirements

- .NET Framework 4.8.1
- Windows OS (uses WMI for hardware identification)
- Internet connection for initial activation (offline afterward)

## Security Features

- **RSA Signature Verification** - Licenses are digitally signed
- **Hardware Fingerprinting** - CPU + Motherboard serial numbers
- **Time Tampering Detection** - NTP sync validation
- **Secure Registry Storage** - Computer ID in HKLM

## Sample Applications

We provide sample applications demonstrating real-world usage patterns:

### WiX Installer Custom Action

The [WiX Custom Action Sample](samples/WixCustomAction/) demonstrates how to integrate license management into a WiX installer:
- Register computers during installation
- Unregister computers during uninstallation
- Pass configuration via CustomActionData

```csharp
// Example custom action
[CustomAction]
public static ActionResult InstallLicense(Session session)
{
    var preferences = GetPreferences(session, "ProductId");
    var context = new LicHandlingContext(preferences);
    var handler = new LicenseHandlingInstall(context, null);
    handler.HandleLicense();
    return ActionResult.Success;
}
```

See the [sample README](samples/WixCustomAction/README.md) for complete setup instructions.

## Migrating from v1.x

Version 2.0.0 introduces a breaking change: the namespace has been renamed from `Hymma.Lm.EndUser` to `LicenseManagement.EndUser`.

### Steps to Migrate

1. **Update NuGet Package Reference**
   ```bash
   # Remove old package
   dotnet remove package Hymma.Lm.EndUser

   # Add new package
   dotnet add package LicenseManagement.EndUser
   ```

2. **Update Namespace Imports**
   Replace all occurrences:
   ```csharp
   // Old
   using Hymma.Lm.EndUser;

   // New
   using LicenseManagement.EndUser;
   ```

3. **Update Assembly References** (if using direct DLL reference)
   - Old: `Hymma.Lm.EndUser.dll`
   - New: `LicenseManagement.EndUser.dll`

### What Changed

| v1.x | v2.0.0 |
|------|--------|
| `Hymma.Lm.EndUser` namespace | `LicenseManagement.EndUser` namespace |
| `Hymma.Lm.EndUser.dll` | `LicenseManagement.EndUser.dll` |
| NuGet: `Hymma.Lm.EndUser` | NuGet: `LicenseManagement.EndUser` |

All classes, methods, and APIs remain unchanged - only the namespace has been updated for consistency.

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for version history and release notes.

## License

MIT - See [LICENSE](LICENSE) for details.

## Related Packages

- [LicenseManagement.Client](https://www.nuget.org/packages/LicenseManagement.Client) - Server-side SDK for vendors
- [LicenseManagement.EndUser.Wpf](https://www.nuget.org/packages/LicenseManagement.EndUser.Wpf) - WPF UI components

## Documentation

- [API Documentation](https://license-management.com/docs/)
- [LLMs.txt for AI Tools](https://license-management.com/llms.txt)
