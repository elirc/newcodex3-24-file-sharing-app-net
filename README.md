# 24. File Sharing App (.NET + React)

ASP.NET Core minimal API and React TypeScript twin of the Dropbox-lite app in [elirc/newcodex3-24-file-sharing-app](https://github.com/elirc/newcodex3-24-file-sharing-app): folders, upload "presigning" with a quota check, upload completion, password-protected expiring share links, and a quota endpoint.

## What is actually inside

- **One server file.** [server/Program.cs](server/Program.cs) (93 lines): seven endpoints, a SHA-256 helper, and the record types. Storage is three in-memory lists seeded with three folders and one 2.4 MB file for user `u-ada`.
- **No packages.** [FileSharing.Api.csproj](server/FileSharing.Api.csproj) targets `net8.0` with only the Web SDK: no AWS SDK, no database, no authentication. Presigned URLs are placeholder strings ending in `signature=demo`.
- **Caller identity is a field in the request** (`userId` query parameter or `OwnerId` in the body), not a login.
- **Share links** use 24 random bytes as a hex token and an optional password stored as unsalted SHA-256.
- **The React client is a static mock**: three hard-coded files, a fake progress bar, and a fixed `2.4 GB / 5 GB` label. It never calls the API.

## Running it

Not run for this guide. With the .NET 8 SDK, `dotnet run --project server` should start the API. The client is a standalone Vite package, but its `tsconfig.json` extends `../../../tsconfig.base.json`, which exists only in the parent monorepo [elirc/newcodex3](https://github.com/elirc/newcodex3).

## Production direction (not implemented here)

- Metadata in Postgres, bytes in S3-compatible storage, URLs presigned server-side after ownership and quota checks.
- Upload sessions stored server-side, and completion that verifies the object's real size before the file becomes visible.
- Opaque share tokens and password hashes stored, never the raw values.

[docs/upskill.md](docs/upskill.md) walks every endpoint with line references, lists verified defects (several are exploitable because completion trusts the request body), compares this twin with the TypeScript one, and gives exercises with Checks that run without `dotnet`.
