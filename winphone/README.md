# LunaStore for Windows Phone

UWP client for [LunaStore](https://lunastore.app) targeting Windows 10 Mobile with desktop Windows 10/11 used for development.

## Status

- Core API client and tests: ready.
- UWP application shell: next, requires the UWP toolchain.
- Source code contains no comments.

## Layout

```
winphone/
  LunaStore.WinPhone.sln
  Directory.Build.props
  src/LunaStore.Core/          API client, models, auth, pagination
  tests/LunaStore.Core.Tests/  xUnit tests for the core
```

## Build and test

```
dotnet test winphone/LunaStore.WinPhone.sln
```

## API

Base URL: `https://api.lunastore.app`.

- API version: v3 only.
- Authentication: JWT bearer, access 24 hours, refresh 7 days with rotation.
- Pagination: default 20, maximum 100, follow `next` and `previous`.
- Errors: `application/problem+json`; surface `code`, `detail`, `errors`.
- Limits: respect `X-RateLimit-Limit` and `Retry-After` on HTTP 429.
- Downloads: `download_url` redirects to the CDN; never forward the bearer token to the file host.
- TLS: the API requires TLS 1.2 or newer.

## Product decisions

- Platform filter is always visible at the top; the default is the current device platform.
- Incompatible applications stay visible but have no install action.
- Tabs: catalog, search, favorites, profile, settings on the right.
- UI languages: Russian and English.
- Windows 10 Mobile is the deployment target; Windows 10/11 desktop is the test target.

## Repository note

The GitHub repository uses SHA-256 object IDs. The .NET 8 SDK SourceLink build task cannot read that repository format, so `Directory.Build.props` disables source-link and source-revision queries. Do not remove it while the SDK remains on version 8.
