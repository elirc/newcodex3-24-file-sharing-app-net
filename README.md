# 24. File Sharing App (.NET + React)

ASP.NET Core and React TypeScript clone for a Dropbox-lite app with folders, multi-file uploads, presigned URLs, share links, passwords, expiry, and storage quotas.

## What is inside

- Minimal API for folder browsing, upload session creation, quota checks, share links, and secure download authorization.
- React UI for folder navigation, upload progress, and share-link state.
- Docs covering S3 presigned flows, resumable chunks, quotas, and secure token design.

## Production architecture

- Store metadata in Postgres and binary objects in S3-compatible storage.
- Presign upload URLs server-side after quota and ownership checks.
- Track upload sessions and committed object sizes before making files visible.
- Hash share passwords and store only opaque tokens.
