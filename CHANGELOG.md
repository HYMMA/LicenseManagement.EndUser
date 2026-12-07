# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [4.0.1] - 2026-12-08

4.0.0 with the publishing fix; no code change. The 4.0.0 publish was refused by nuget.org (the
stored API key had expired), so 4.0.1 is the first version on NuGet with the test-mode refusal.
AssemblyVersion stays 4.0.0.0; only the package and file versions move.

### Fixed

- **NuGet publishing** uses nuget.org trusted publishing (`NuGet/login`, pinned to a commit), and
  the workflow stops before packing when nugetSpec.nuspec's version differs from the tag.

## [4.0.0] - 2026-12-08

### Changed (behaviour change)
- **Test-mode licenses are refused by default.** A license issued by the license
  server's test mode (sandbox) carries `LiveMode` false. It used to be accepted
  like a live one; it is now refused at launch and install with
  `TestModeLicenseException`, and by `LicenseFileImporter` with
  `LicenseImportOutcome.TestModeLicense`. A refused license is never written to
  the license folder, so a working file stays. Uninstall still frees this
  computer's seat for a test-mode license; when the license it re-fetches
  afterwards is test-mode and refused, the uninstall ends as a success and
  writes nothing. A license without a `LiveMode` element (older files) is
  live, as before.
- **Upgrading: test builds need the opt-in.** If your test builds use a test API
  key (test mode), set `PublisherPreferences.AllowTestModeLicenses = true` in
  those builds' code. It is code only: there is no environment variable, file or
  registry value for it, so a customer cannot turn it on. Release builds leave it
  unset.

### Open before the Wpf / Avalonia UI packages move to 4.0.0
- The refused license's model is already in `LicHandlingContext.LicenseModel`
  (`LicenseParsingHandler` stores it before the check): both UI packages draw
  its status, dates and buyer email behind the error. They must not.
- Avalonia shows "An unexpected error occurred" for `TestModeLicenseException`;
  it must show the exception's message.
- Neither UI package can pass `AllowTestModeLicenses`; add it in code only. It
  must never come from WPF's app.config loader.

### Integration suite (LicenseManagement.EndUser.Test), known failures
Run against a local server on the integration databases, freshly seeded each run:
55 of 68 pass, for 4.0.0 and for 3.5.0 (master) alike. The same 13 fail on both,
none of them because of the test-mode refusal (the suite's `MST_` key is live, so
its licenses carry `LiveMode` true):
- `LicenseStatusTests.ShouldDetect_ExpiredLicense`
- `LicenseStatusTests.ShouldDetect_ReceiptExpired`
- `LicenseStrategyTests.OnLaunch_ShouldAlways_SetStatus` (Expired, ReceiptExpired)
- `LicenseStrategyTests.OnUninstall_FromServer_shouldUnregisterComputer` (ReceiptExpired)
- `LicenseStrategyTests.OnUninstall_ShouldGetLicOnline`
- `LicenseStrategyTests.OnUninstall_ShouldUseHardwareMachineId_NotLicFileComputerId`
- `LicenseStrategyTests.OnUninstall_WhenNoLicFileOnDisk_ShouldSucceedViaApiChain`
- `LicenseStrategyTests.OnUninstall_WrittenLicFile_ShouldBeInUnregisteredState`
  (InvalidTrial, ReceiptExpired, ReceiptUnregistered, Valid, ValidTrial)

The suite's `TestServer` asks for `GET api/PublicKey`, which the server answers 404:
that endpoint no longer exists. The SDK itself has fetched the key from
`api/signingKeys/.xml` in every 3.x release; with a client key the live server
answers that with the `<RSAKeyValue>`, so shipped add-ins are not affected. The
fixture should switch to `signingKeys/.xml`. Seeding the database with `sqlcmd`
needs `-I` (QUOTED_IDENTIFIER on).

### Added
- `LicenseModel.LiveMode`, `PublisherPreferences.AllowTestModeLicenses`,
  `TestModeLicenseException`, `LicenseImportOutcome.TestModeLicense`.

`AssemblyVersion` and `AssemblyFileVersion` are `4.0.0.0`. The assembly identity
changes with the major so that, in a host process shared by several add-ins, a
3.x copy loaded first cannot serve a 4.0 consumer without the refusal (.NET
Framework loads both; .NET's default load context fails loudly instead).
Assemblies built against 3.x that load alongside it (the Wpf / Avalonia UI
packages) should be rebuilt against 4.0; add-ins that resolve the SDK by file
name through `AssemblyResolve` keep working without a binding redirect. In a
.NET host, add-ins of the same publisher that share the default load context
should move to 4.0 together.

## [3.5.0] - 2026-10-15

### Added
- **`LicenseFileImporter`** installs a license file the user got outside the SDK -
  downloaded from the vendor's portal or received by email - for computers that
  can't reach the license server. The file is checked exactly as a launch checks it
  (vendor signature, product, this computer) before it replaces anything, so a wrong
  or tampered file never displaces a working one.
- **`LicenseFileLocation`** exposes the license folder, including the
  `%localappdata%\License-Management.com\{VendorId}` form the portal and emails tell
  users to open, so a host UI shows the same path.
- **`NetworkUnavailableException.Reason` and `.Host`.** A transport failure now says
  what failed - DNS, TLS, proxy, timeout or connection - and the message names the
  host to allow. It used to read "could not connect" for everything, which sent an
  App Store reviewer whose DNS returned no record for the server (11004) to check an
  internet connection that was fine.

### Fixed
- **The current user's license file now wins over the registry pointer.** The pointer
  lives in HKLM (machine-wide) but records whichever user's `%LOCALAPPDATA%` wrote it,
  and on real machines it pointed into `C:\Users\Default`. It was trusted first, so a
  file placed in the right folder was ignored. Files are also always WRITTEN to the
  current user's folder now, never wherever the pointer led.
- The final attempt of a request that timed out surfaced as "A task was canceled";
  it is now a `NetworkUnavailableException` with `Reason = Timeout`. The final
  attempt of a failed request is now logged too - it carries the cause.
- **net8: the signed-in user's credentials are offered to the system proxy**
  (`DefaultProxyCredentials`), as a browser does. An authenticating company proxy
  answered 407 and the license check failed while the browser worked. The net481
  build is unchanged.

## [3.4.1] - 2026-09-09

### Fixed
- The package version and the assembly's own `AssemblyFileVersion` are kept in
  separate files, and 3.4.0 shipped a DLL still stamped `3.3.0.0`. Nothing
  malfunctioned, but anyone reading the version off the binary during a support
  call would have been told the wrong release. The stamp now matches, and
  `publish.yml` fails the release if the two ever disagree again.
## [3.4.0] - 2026-09-09

### Security
- **net8 dependencies moved to 10.0.12.** `System.Security.Cryptography.Xml`
  and `System.Management` were pinned at `9.0.17`, which carries
  [GHSA-23rf-6693-g89p](https://github.com/advisories/GHSA-23rf-6693-g89p) and
  four sibling advisories (affected range 9.0.0-9.0.17, fixed in 9.0.18). A
  Black Duck scan on an Autodesk App Store submission rejected the package over
  exactly this. 10.0.x was chosen over 9.0.18+ because the whole 9.0.x line
  leaves support on 10 November 2026, while 10.0.x is serviced to November 2028.

### Notes
- **This is not a .NET 10 migration.** The assembly still targets
  `net8.0-windows`; the 10.0.x packages ship a real `lib/net8.0` asset, so
  consumers keep running on .NET 8 hosts. That matters for Autodesk Inventor,
  where 2025.0-2025.4 and 2026.0-2026.3 host .NET 8 while 2025.5, 2026.4 and
  2027 host .NET 10 — one `net8.0-windows` assembly covers both.
- The `net481` build is untouched, so SOLIDWORKS consumers are unaffected.

### Added
- `LicenseManagement.EndUser.Net8.Tests` — an offline, hermetic test project for
  the net8 leg. The existing `LicenseManagement.EndUser.Test` targets net481 and
  therefore exercises the BCL's XML-DSig implementation, never the NuGet package,
  so it could not have caught a regression here. The new suite verifies licence
  documents signed under 9.0.17 against the current stack, plus tamper,
  wrong-key, signature-wrapping and private-key-material rejection.
- `LicenseSignatureValidationHandler.IsSigValid` and `IsPublicOnlyKey` are now
  `internal` rather than private so those tests drive the real code path.
## [3.3.0] - 2026-08-26

### Added
- **Machine identity v2.** `ComputerId` now also fingerprints the per-install
  Windows `MachineGuid` (`MachineIdV2`); `EffectiveMachineId` (v2 when
  available, else v1) is what the client sends as `MacAddress`, with the v1
  id riding along as `LegacyMacAddress` (POST body + GET query, plus `name`)
  so the server can re-key this machine's existing Computer row instead of
  minting a fresh trial. Fixes real-world collisions: the v1 sources
  (`ProcessorId` + baseboard serial) are shared across unrelated machines —
  same CPU model, placeholder OEM serials — which let one customer's brand-new
  install adopt another customer's expired-trial row.
- `ComputerIdValidatorHandler` accepts a license bound to either the v2 or the
  legacy v1 id, so `.lic` files from the wild keep validating.
- Byte-parity with `license-management-core`'s `hlm_machine_id_win_v2`
  (verified against an independent registry+SHA256+Crockford oracle in
  `DeviceIdTests`).

### Notes
- Requires the license server with legacy re-key support (deployed 2026-08-26);
  against an older server a v2 client would register as a new computer.

## [3.2.0] - 2026-07-09

### Added
- **Compact license formats for embedded consumers.** New
  `CompactLicense.FetchAsync(apiKey, computerId, productId, format, validDays, ct)`
  and `LicenseApiEndPoint.GetCompactLicense[Async]` fetch a compact signed token in
  `jws`, `es256`, or `eddsa` format (via the API `?format=` parameter), for hosts that
  verify a signed token offline (e.g. the CADshift nesting engine). The XML license
  flow is unchanged and remains the default. Shipped on both `net481` and
  `net8.0-windows7.0`.

### Fixed
- **Null-safe `ReceiptExpiredHandler`** for receipt-less license files — it no longer
  throws when a license file has no attached receipt.

## [3.1.1] - 2026-06-17

### Fixed
- **net8 `WebApiClient` DNS staleness.** The net8.0-windows client now uses a
  `SocketsHttpHandler` with `PooledConnectionLifetime = 2 min`, so a long-lived,
  process-wide client re-resolves DNS periodically (matching the net481 factory's
  connection-lease recycle). Previously it pinned connections to the first resolved
  IP for the life of the process — a server IP/failover change broke license checks
  until the host restarted. net481 path unchanged.
- **HTTPS guard now checks the address actually used.** The public-key fetch guard
  validated the compile-time `Constants.BaseAddress` (always https) rather than the
  effective `LicenseHandlingOptions.ServerBaseAddress` used by the HTTP layer. It now
  guards the effective address and permits http only for a loopback host, so the
  local test/dev server still works while a misconfigured non-local http endpoint is
  refused (the public key is the signature trust root).

## [3.1.0] - 2026-06-16

### Added
- **net8.0-windows target.** The package now ships `lib/net8.0-windows7.0` alongside the
  existing `lib/net481`, so .NET 8 desktop hosts (e.g. the CadShift for Inventor add-in)
  can consume the SDK directly. Built by a sibling project
  (`LicenseManagement.EndUser.Net8`) that links the exact same sources — there is **no
  change to the net481 assembly** the existing SolidWorks add-in depends on.

### Internal
- `WebApiClient` selects a plain pooled `HttpClient` on net8 (the built-in
  `SocketsHttpHandler` already pools per host) via `#if NET8_0_OR_GREATER`; the net481
  path still uses `PerHostHttpClientFactory` unchanged. No behavioural difference.
- On net8, `System.Management` and `System.Security.Cryptography.Xml` (BCL on net481) are
  referenced as packages; `DeviceId*` are package references instead of ILRepack-merged.
  The net481 build remains ILRepack-merged exactly as before.

## [3.0.2] - 2026-05-15

### Fixed
- `LicenseHandlingUninstall`: reverted the 3.0.1 disk-read approach and restored the original
  server chain (`ApiGetComputerHandler` → `ApiGetProductHandler` → `ApiPostLicenseHandler` →
  `ApiGetLicenseHandler`). The disk-read approach broke two invariants: (1) if the license file
  was deleted the computer could never be unregistered; (2) a license file shared between machines
  could unregister the wrong seat because computer identity was read from the file instead of from
  the live hardware `ComputerId.Instance.MachineId`. The server chain always resolves identity from
  hardware, handles a missing file gracefully (POST returns 409 = license exists → GET it), and
  writes the updated unregistered license back to disk via `LastLicenseHandler`.

## [3.0.1] - 2026-05-15

### Fixed
- `LicenseHandlingUninstall` now reads the license from disk instead of going through the install
  chain; the old path required the real machine's DeviceId to be registered on the server, which
  broke uninstall when the machine identity differed from the seed data.
- `LicenseSignatureValidationHandler`: the "stale license" recovery branch now fetches the current
  server public key first. If the fresh key validates the file the handler proceeds (genuine key
  rotation); if the fresh key still fails the handler throws `CryptographicException` (file was
  tampered). Previously the branch always re-fetched the full license from the server, silently
  healing tampered files rather than surfacing the error.

### Internal
- `ComputerId.MachineId` and `MachineName` setters changed from `private` to `internal` to allow
  test fixtures to spoof machine identity without DeviceId hardware reads.
- CI `build.yml`: test step disabled (`if: false`) — all 62 tests are integration tests that
  require the audit-fix backend. See workflow comments for the plan to re-enable in CI.

## [3.0.0] - 2026-05-15

Audit-driven hardening release. See `docs/audit2026-05-15.md` for the full audit report.

### Added
- `ILicenseLogger` interface for consumer-supplied observability (request URL, status code, latency, masked API key, correlation id).
- Centralized HTTP helper (`Utilities/ApiHttp.cs`) with: 15s default `Timeout`, 3-attempt retry-with-backoff for 429/503 (capped ~10s for CA safety), `Retry-After` honoring, `X-Correlation-Id` propagation, `Idempotency-Key` on POSTs, RFC 7807 problem+json body parsing on non-2xx, `CancellationToken` end-to-end.
- New typed exceptions: `InvalidApiKeyException`, `RateLimitException`, `NetworkUnavailableException`, `ProblemDetailsException`.
- `PublisherPreferences.ToString()` override that masks the API key (last 4 chars only) so reflexive `session.Log("{0}", preferences)` calls in WiX custom actions stop leaking secrets.
- `LicenseHandlingOptions` with `MaxRetryDuration`, `RequestTimeout`, `Logger` so MSI custom actions can bound wall-clock duration.

### Changed
- **BREAKING**: `LicenseValidationHandler` is now `internal`. Consumers should not subclass it.
- **BREAKING**: `*ApiEndPoint` classes (`ComputerApiEndPoint`, `LicenseApiEndPoint`, `ProductApiEndPoint`, `DateTimeApiEndPoint`) are now `internal`.
- **BREAKING**: `MainRegistryKeyInHKLM`, `MainRegistryKeyInHkcu`, `NullDeviceIdFormatter` are now `internal`.
- **BREAKING**: `Constants.DefaultLicFileRootDir` is now a get-only property (was a mutable static field).
- `LicHandlingContext.SetLicenseData` is now `internal` (exposed to the test project via `InternalsVisibleTo`; the test project is signed with the same `HymmaLm.snk` key).
- `LicenseSignatureValidationHandler` now sets `XmlResolver = null` before `LoadXml`, validates the public key contains no private-key elements (`<P>`, `<Q>`, `<D>`), and refuses to fetch the public key over plain HTTP.
- `ErrorHandler` now throws typed exceptions instead of base `System.Exception`. Sync and async paths translate exceptions consistently.
- `ConfigureAwait(false)` applied across all `await` calls inside library handlers and endpoint helpers.
- Sync endpoint methods now wrap `.GetAwaiter().GetResult()` in `Task.Run(…)` to defensively escape any caller-supplied sync context (matters for SolidWorks STA host; CA host is unaffected).
- `AuthorizedRequest` now ORs `SecurityProtocolType.Tls12` onto `ServicePointManager.SecurityProtocol` instead of replacing it (no longer downgrades hosts that have TLS 1.3 enabled).

### Fixed
- `NtpConnection.GetUtc` socket leak when `Connect`/`Send` throws before the `try` block (now wrapped in `using`).
- `TimeSyncDiagnostic` `ManagementObjectSearcher` and `ManagementObject` items not disposed → WMI handle leak.
- `Console.WriteLine` calls removed from library code (was polluting WiX custom-action MSI logs and service hosts).
- `await nextHandler?.HandleContextAsync(context)` patterns in `LastLicenseHandler` and `UnregisterReceiptHandler` (would `await null` → `NullReferenceException`).
- `ArgumentNullException("computer info is empty")` parameter-name vs message bug across all `*ApiEndPoint` classes.
- ILRepack `Delete` task had a stray space in `$(OutDir) Microsoft.DotNet.PlatformAbstractions.dll` causing the file to leak through to the package.
- Version drift: `nugetSpec.nuspec`, `AssemblyInfo.cs`, and CHANGELOG are now reconciled via this 3.0.0 entry.
- Empty stub files `License/Handlers/ApiPatchLicenseHandler.cs` and `License/Handlers/LicenseHandler.cs` deleted.

### Test project
- Renamed remaining `Hymma.Lm.EndUser` namespace references to `LicenseManagement.EndUser` (they had been missed in the 2.0.0 rename, so the test project was uncompilable).

### Migration from 2.0.x
- If you were subclassing `LicenseValidationHandler` directly, your code will no longer compile. Use the public entry points (`LicenseHandlingInstall`, `LicenseHandlingLaunch`, `LicenseHandlingUninstall`) and supply behavior via `LicenseHandlingOptions` callbacks instead.
- If you were calling `*ApiEndPoint` classes directly, switch to the high-level handlers.
- If you were assigning to `Constants.DefaultLicFileRootDir`, remove the assignment — the path is now fixed.

## [2.0.1] - 2026-02-05

### Changed
- Clarified that trial end date is server-driven in documentation.

## [2.0.0] - 2024-12-18

### Changed
- **BREAKING**: Renamed package from `Hymma.Lm.EndUser` to `LicenseManagement.EndUser`
- **BREAKING**: Renamed namespace from `Hymma.Lm.EndUser` to `LicenseManagement.EndUser`
- **BREAKING**: Renamed assembly from `Hymma.Lm.EndUser.dll` to `LicenseManagement.EndUser.dll`

### Migration
- Update NuGet package reference from `Hymma.Lm.EndUser` to `LicenseManagement.EndUser`
- Update all `using Hymma.Lm.EndUser;` to `using LicenseManagement.EndUser;`
- Update any direct DLL references to the new assembly name

## [1.2.0] - 2024-12-14

### Changed
- Bumped version to align with assembly version 1.3.0.0

### Fixed
- Fixed Dictionary serialization issue with Metadata property - changed to List<MetadataEntry> for XML serialization compatibility
- License files now saved with .lic extension with backwards compatibility for reading old .xml files

## [1.0.0] - 2024-12-11

### Added

- Initial public release of LicenseManagement.EndUser SDK
- `LicenseHandlingInstall` - Installation-time license registration
- `LicenseHandlingLaunch` - Application launch license validation
- `LicenseHandlingUninstall` - Uninstall-time seat release
- `PublisherPreferences` - Configuration class for vendor settings
- `LicHandlingContext` - State management with event-driven callbacks
- License status evaluation (Valid, ValidTrial, InValidTrial, Expired, etc.)
- RSA digital signature verification for license files
- Hardware identification using DeviceId library
- Registry-based computer ID storage
- Local license file caching for offline support
- NTP time sync detection for anti-tampering
- Custom metadata support for licenses
- Comprehensive exception hierarchy
