# LunaStore for Windows Phone

UWP client for [LunaStore](https://lunastore.app) targeting Windows 10 Mobile with desktop Windows 10/11 used for development.

## Status

- Core API client and tests: ready.
- UWP application: sources ready, built on GitHub Actions because the local machine has no UWP toolchain.
- Source code contains no comments.

## Layout

```
winphone/
  LunaStore.WinPhone.sln      core and tests
  Directory.Build.props
  src/LunaStore.Core/         API client, models, auth, pagination
  src/LunaStore.App/          UWP application, built with msbuild
  tests/LunaStore.Core.Tests/ xUnit tests for the core
.github/workflows/winphone.yml builds the packages
```

## Build and test

Core and tests:

```
dotnet test winphone/LunaStore.WinPhone.sln
```

The UWP project needs the UWP workload and a Windows 10 SDK. It builds with msbuild, not with the .NET SDK:

```
msbuild winphone\src\LunaStore.App\LunaStore.App.csproj /restore /p:Configuration=Release /p:Platform=ARM
```

`winphone.yml` runs the tests and publishes signed ARM and x86 packages on every push to `winphone`. Packages and the signing certificate are in the `LunaStore-winphone` artifact.

## Install on the phone

1. Download the workflow artifact and unpack it.
2. Install `LunaStore.cer` into the trusted root store: copy it to the phone, tap it, choose the certificate store. Alternatively upload it through the device portal under certificates.
3. Install the package through the device portal: `https://<phone-ip>:50443`, Apps, install, choose the `.appx` for the device architecture. Real Lumias and most phones are ARM; the Windows 10 Mobile emulator is x86.

Requirements: device portal enabled in Settings, Developer mode, same network as the computer.

## API

Base URL: `https://api.lunastore.app`.

- API version: v3 only.
- Authentication: JWT bearer, access 24 hours, refresh 7 days with rotation.
- Pagination: default 20, maximum 100, follow `next` and `previous`.
- Errors: `application/problem+json`; surface `code`, `detail`, `errors`.
- Limits: respect `X-RateLimit-Limit` and `Retry-After` on HTTP 429.
- Downloads: `download_url` redirects to the CDN; never forward the bearer token to the file host.
- TLS: the API requires TLS 1.2 or newer and the certificate chain ends at ISRG Root X1.

## Product decisions

- Platform filter is visible in Catalog, Search and Collections; the selected platform is the default scope.
- Compatible applications show download/install; incompatible applications stay visible and can be downloaded only when the setting is enabled (no auto install/launch).
- Tabs: catalog, search, collections, profile, development, settings.
- Downloads icon above tabs shows active downloads, recent history and available updates.
- Settings include language, incompatible-download toggle, debug info, and managed storage usage/clear cache.
- Profile shows avatar and profile data from the API.
- UI languages: Russian and English; a language change applies after a restart.
- Windows 10 Mobile is the deployment target; Windows 10/11 desktop is the test target.

## Known limits

- The phone catalog of the API is mostly WP 8.1 `.xap` files. Windows 10 Mobile cannot install a `.xap` directly; the app can download the file but cannot deploy it as a modern package.
- Managed storage counter includes compatible app downloads saved by the app. Incompatible downloads saved to the system Downloads folder and already installed other apps are not counted.
- Windows 10 Mobile stopped receiving root certificate updates in 2017, so trust in ISRG Root X1 must be checked on the device before the API is reachable. Open `https://api.lunastore.app/v3/health/` in Edge on the phone: `{"status":"ok"}` means the chain is trusted.
- The signing certificate is generated on every build. Reinstalling over an installed build with a different certificate fails; uninstall the old package first.
- Tile text is updated on app launch; pinned tile content depends on the Windows 10 Mobile tile template/size.

## Repository note

The GitHub repository uses SHA-256 object IDs. The .NET 8 SDK SourceLink build task cannot read that repository format, so `Directory.Build.props` disables source-link and source-revision queries. Do not remove it while the SDK remains on version 8.
