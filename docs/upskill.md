# File Sharing (.NET) Upskill Notes

This is the ASP.NET Core minimal API + React twin of the TypeScript `24-file-sharing-app` ([elirc/newcodex3-24-file-sharing-app](https://github.com/elirc/newcodex3-24-file-sharing-app)). The whole server is [Program.cs](../server/Program.cs) (93 lines). Read it once top to bottom, then use this guide. Nothing was run with `dotnet`; framework-default behaviour is marked **(verify)**.

## What Is Actually Here

- Seed data ([L9-L20](../server/Program.cs#L9-L20)): a global `quotaBytes` of 5,000,000,000 (decimal 5 GB, not 5 GiB); folders `fold-root`, `fold-design`, `fold-legal` for `u-ada`; one file `file-1` of 2,400,000 bytes; no shares.
- Storage: `List<Folder>`, `List<FileObject>`, `List<ShareLink>`, shared across requests.
- CORS allows any origin, header, and method ([L5](../server/Program.cs#L5)).
- "Presigned" URLs are string templates ([L43](../server/Program.cs#L43), [L69](../server/Program.cs#L69)); no S3 call is made anywhere.

## Endpoint Map

| Method + path | Lines | Behavior |
| --- | --- | --- |
| `GET /api/folders/{folderId}?userId=` | [L22-L27](../server/Program.cs#L22-L27) | Folder plus child folders and files, filtered by the `userId` the caller sends |
| `POST /api/folders` | [L29-L34](../server/Program.cs#L29-L34) | Creates `fold-{Count+1}` for the `OwnerId` in the body; parent not checked |
| `POST /api/uploads/presign` | [L36-L44](../server/Program.cs#L36-L44) | Quota check (sum of the owner's file sizes), builds an object key and an upload session, returns a fake URL valid "15 minutes" |
| `POST /api/uploads/complete` | [L46-L51](../server/Program.cs#L46-L51) | Creates a file record from **every field in the body** |
| `POST /api/files/{fileId}/shares` | [L53-L61](../server/Program.cs#L53-L61) | Owner check by body `OwnerId`, random hex token, optional SHA-256 password |
| `POST /api/shares/{token}/download` | [L63-L70](../server/Program.cs#L63-L70) | Expiry check, password check (401 on mismatch), fake download URL |
| `GET /api/users/{userId}/quota` | [L72-L76](../server/Program.cs#L72-L76) | `used`, `quota`, `remaining` for any user id |

## Trace: Upload, Then Share

1. `POST /api/uploads/presign` with `{ "ownerId": "u-ada", "folderId": "fold-design", "fileName": "deck.pdf", "sizeBytes": 80000000 }`. [L38](../server/Program.cs#L38) sums the owner's existing files; [L39](../server/Program.cs#L39) returns `409` with a plain string if `used + size > quota`. [L41](../server/Program.cs#L41) builds `objects/{owner}/{guid}/{fileName}`. [L42](../server/Program.cs#L42) picks `Multipart` because 80 MB is over the 50,000,000-byte threshold. The `UploadSession` is returned to the caller but **not stored** anywhere.
2. The client would upload bytes to the URL (nothing real here).
3. `POST /api/uploads/complete` with `ownerId`, `folderId`, `fileName`, `sizeBytes`, `objectKey`. [L48-L49](../server/Program.cs#L48-L49) records exactly what was sent. There is no session id to look up, so the server cannot tell whether this completion matches any presign.
4. `POST /api/files/file-2/shares` with `{ "ownerId": "u-ada", "expiresAt": "2026-12-31T00:00:00Z", "password": "hunter22" }`. [L55](../server/Program.cs#L55) checks the file belongs to the body's `OwnerId`; [L57](../server/Program.cs#L57) makes a 48-character hex token; [L58](../server/Program.cs#L58) stores the token itself and `sha256(password)`.
5. `POST /api/shares/{token}/download` with `{ "password": "hunter22" }`. [L65](../server/Program.cs#L65) finds the share by plain token comparison; [L66](../server/Program.cs#L66) 404s if missing or expired; [L67](../server/Program.cs#L67) returns 401 on a wrong password; [L69](../server/Program.cs#L69) returns the file name and a fake download URL. No download counter exists.

## Compared With The TypeScript Twin

| Concern | TypeScript twin | This .NET twin |
| --- | --- | --- |
| Identity | `x-user-id` header with a default user | `userId` query value or `OwnerId` body field |
| Data model | One `FileNode` table (`FOLDER`/`FILE`) with `parentId` | Separate `Folder` and `FileObject` records |
| Parent folder check | `assertFolder`: exists, owned, is a folder | None on create or complete |
| Quota | Per-user `quotaBytes`/`usedBytes` columns (`BigInt`) | One global `long` constant; usage summed per request |
| Presigning | AWS SDK v3, 900 s PUT, 300 s GET | String templates |
| Upload session | Stored row; completion looks it up | Returned, never stored; completion trusts the body |
| Size accounting | Declared size added on complete | Declared size stored on complete |
| Share token | 32 random bytes, only SHA-256 stored | 24 random bytes as hex, stored and compared raw |
| Share password | bcrypt, cost 12 | Unsalted SHA-256 |
| Download limits | `maxDownloads` + counter | None |
| Wrong password | 409 | 401 |
| JSON numbers | `BigInt` breaks `res.json` (TS Finding 1) | `long` serializes as a JSON number |
| Invalid input | zod errors become 500 | Model binding failures are 400 from the framework **(verify)** |

## Findings Worth Discussing

1. **Completion lets anyone claim any object.** [L46-L51](../server/Program.cs#L46-L51) takes `OwnerId` and `ObjectKey` from the body. An attacker can complete with `ownerId: "attacker"` and `objectKey: "objects/u-ada/brand-guide.pdf"` (the seeded key, [L18](../server/Program.cs#L18)), then share their new "file" and receive a download URL for Ada's object. With real presigning this is a cross-tenant data leak. The fix is to store the session at presign and complete by session id only.
2. **Negative sizes raise the quota.** `SizeBytes` is a `long` with no lower bound. A presign with a negative size passes the check, and a completion with a negative size lowers the owner's computed usage, after which uploads over 5 GB pass. Verified by porting the arithmetic (Exercise 3).
3. **Identity is a parameter.** Every ownership check compares against a value the caller supplies ([L24](../server/Program.cs#L24), [L55](../server/Program.cs#L55)); `GET /api/users/{userId}/quota` ([L72-L76](../server/Program.cs#L72-L76)) reveals anyone's usage.
4. **Share secrets stored raw.** The token is stored and compared as-is ([L58](../server/Program.cs#L58), [L65](../server/Program.cs#L65)), and the password hash is unsalted SHA-256 ([L80](../server/Program.cs#L80)), so identical passwords produce identical hashes and a leaked list is open to fast dictionary attacks. The `!=` comparison at [L67](../server/Program.cs#L67) is not constant-time. Use `PasswordHasher<T>` or another slow, salted hash, and store `SHA-256(token)` instead of the token.
5. **Share creation returns the secrets.** [L60](../server/Program.cs#L60) returns the whole `ShareLink` record, including `Token` (expected, the owner needs it once) and `PasswordHash` (not needed).
6. **Missing `ExpiresAt` creates a dead link.** If the body omits `expiresAt`, the record parameter should bind to `default(DateTimeOffset)`, year 1 **(verify)**, so [L66](../server/Program.cs#L66) treats the share as expired immediately. A past date is accepted too.
7. **Folders are unchecked.** `POST /api/folders` ([L29-L34](../server/Program.cs#L29-L34)) accepts any `ParentId`, including another user's folder or one that does not exist, and duplicate names. Completion accepts any `FolderId` as well.
8. **The file name goes into the key verbatim.** [L41](../server/Program.cs#L41) interpolates `FileName`, so names containing `/` change the key's apparent hierarchy. S3 keys are flat strings, so this is a hygiene issue rather than path traversal, but it is the kind of input a reviewer should normalize.
9. **Unsafe shared state.** `List<T>` is not thread-safe; ids come from `Count + 1` ([L31](../server/Program.cs#L31), [L48](../server/Program.cs#L48), [L58](../server/Program.cs#L58)), so concurrent requests can mint duplicate ids, and the quota sum can interleave with an add.

## Exercises

Each **Check** runs with `grep` or plain Node; no `dotnet` needed.

1. **Count endpoints.** **Check:** `grep -c "app.Map" server/Program.cs` prints `7`.

2. **Find every value the server trusts from the body.** Goal: list the fields of `CompleteUploadRequest` ([L90](../server/Program.cs#L90)) and say which ones the server should own.
   **Check:** your list has five fields, and at least `OwnerId`, `SizeBytes`, and `ObjectKey` are marked "server-owned".

3. **Reproduce Finding 2.** Port the quota arithmetic:
   ```js
   import test from "node:test";
   import assert from "node:assert/strict";
   const quotaBytes = 5_000_000_000;
   const files = [{ ownerId: "u-ada", sizeBytes: 2_400_000 }];                       // L16-L19
   const used = (o) => files.filter((f) => f.ownerId === o).reduce((s, f) => s + f.sizeBytes, 0);
   const presignOk = (o, size) => !(used(o) + size > quotaBytes);                      // L38-L39
   test("negative size", () => {
     assert.equal(presignOk("u-ada", -1_000_000_000), true);
     files.push({ ownerId: "u-ada", sizeBytes: -1_000_000_000 });                     // L48: complete trusts the body
     assert.equal(presignOk("u-ada", 5_900_000_000), true);
   });
   ```
   **Check:** `node --test` reports `# pass 1`. Then add a guard `size > 0` and confirm the first assertion now fails.

4. **Unsalted hashes.** Goal: see why SHA-256 alone is a poor password hash.
   **Check:** with `node:crypto`, `sha256("hunter22")` computed twice gives identical hex, and `sha256("")` is `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`, a value anyone can look up.

5. **Token entropy.** **Check:** `crypto.randomBytes(24).toString("hex").length === 48` (192 bits, mirroring `RandomNumberGenerator.GetBytes(24)` at [L57](../server/Program.cs#L57)). Compare with the TS twin's 32 bytes.

6. **Design session-based completion.** Goal: replace [L46-L51](../server/Program.cs#L46-L51).
   **Check:** your design stores `UploadSession` (with owner, folder, key, declared size, expiry) at presign, makes the completion request contain only `sessionId`, and rejects expired or already-completed sessions.

7. **Port the TS twin's share hardening.** Goal: list the changes to bring shares up to [shares/service.ts](https://github.com/elirc/newcodex3-24-file-sharing-app/blob/main/server/src/shares/service.ts).
   **Check:** your list includes storing `SHA-256(token)`, a salted slow password hash, a `MaxDownloads`/`DownloadCount` pair, and a response that omits `PasswordHash`.

## Interview Prompts Grounded In This Code

- Why must an upload session live on the server? Use Finding 1 as the concrete attack.
- What is the difference between hashing a random token and hashing a password? Contrast [L58](../server/Program.cs#L58) and [L80](../server/Program.cs#L80) with the TS twin's SHA-256 + bcrypt split.
- Recomputing usage with `Sum` on every presign ([L38](../server/Program.cs#L38)) is always consistent with the file list. What does it cost at scale, and what race does it still have?
- Which status code fits a wrong share password: 401, 403, or 404? Defend your choice; this twin uses 401 and the TS twin uses 409.

## Verification Notes

Refined on 2026-10-06. Line references were read from source. Finding 2 and Exercises 3 to 5 were checked by porting the quota arithmetic, token generation, and SHA-256 helper to JavaScript and running them with `node --test` (3 tests passing). The Exercise 1 grep was run. `dotnet` was not run; **(verify)** items describe expected framework behaviour.
