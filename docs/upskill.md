# File Sharing Upskill Notes

## Core patterns

- Presign upload URLs only after auth, ownership, file type, and quota checks.
- Complete uploads by verifying object existence and size before creating visible metadata.
- Use multipart upload sessions for large files.
- Keep share tokens opaque and high entropy.
- Hash optional share passwords with a password hash algorithm in production.

## Production checklist

- Never expose raw bucket credentials to the browser.
- Enforce quota before upload and after upload completion.
- Expire public links and signed download URLs separately.
- Scan uploaded files asynchronously before allowing downloads.
- Log share-link access for auditing.

## Interview prompts

- Why do presigned uploads still need server-side completion?
- How do you avoid quota bypass through parallel uploads?
- What should a share token reveal?
- How would resumable uploads recover after network failure?
