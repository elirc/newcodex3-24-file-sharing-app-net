using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var quotaBytes = 5_000_000_000L;
var folders = new List<Folder>
{
    new("fold-root", "u-ada", null, "Home"),
    new("fold-design", "u-ada", "fold-root", "Design"),
    new("fold-legal", "u-ada", "fold-root", "Legal")
};
var files = new List<FileObject>
{
    new("file-1", "u-ada", "fold-design", "brand-guide.pdf", 2_400_000, "objects/u-ada/brand-guide.pdf", DateTimeOffset.UtcNow.AddDays(-2))
};
var shares = new List<ShareLink>();

app.MapGet("/api/folders/{folderId}", (string folderId, string userId) =>
{
    var folder = folders.FirstOrDefault(item => item.Id == folderId && item.OwnerId == userId);
    if (folder is null) return Results.NotFound();
    return Results.Ok(new FolderView(folder, folders.Where(item => item.ParentId == folderId && item.OwnerId == userId), files.Where(item => item.FolderId == folderId && item.OwnerId == userId)));
});

app.MapPost("/api/folders", (CreateFolderRequest request) =>
{
    var folder = new Folder($"fold-{folders.Count + 1}", request.OwnerId, request.ParentId, request.Name);
    folders.Add(folder);
    return Results.Created($"/api/folders/{folder.Id}", folder);
});

app.MapPost("/api/uploads/presign", (PresignUploadRequest request) =>
{
    var used = files.Where(file => file.OwnerId == request.OwnerId).Sum(file => file.SizeBytes);
    if (used + request.SizeBytes > quotaBytes) return Results.Conflict("Storage quota exceeded.");

    var objectKey = $"objects/{request.OwnerId}/{Guid.NewGuid():N}/{request.FileName}";
    var session = new UploadSession($"upl-{Guid.NewGuid():N}", objectKey, request.SizeBytes, request.SizeBytes > 50_000_000 ? UploadMode.Multipart : UploadMode.SinglePart);
    return Results.Ok(new PresignedUpload(session, $"https://s3.example.test/upload/{objectKey}?signature=demo", DateTimeOffset.UtcNow.AddMinutes(15)));
});

app.MapPost("/api/uploads/complete", (CompleteUploadRequest request) =>
{
    var file = new FileObject($"file-{files.Count + 1}", request.OwnerId, request.FolderId, request.FileName, request.SizeBytes, request.ObjectKey, DateTimeOffset.UtcNow);
    files.Add(file);
    return Results.Created($"/api/files/{file.Id}", file);
});

app.MapPost("/api/files/{fileId}/shares", (string fileId, CreateShareRequest request) =>
{
    var file = files.FirstOrDefault(item => item.Id == fileId && item.OwnerId == request.OwnerId);
    if (file is null) return Results.NotFound();
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
    var share = new ShareLink($"shr-{shares.Count + 1}", fileId, token, request.ExpiresAt, request.Password is null ? null : Hash(request.Password));
    shares.Add(share);
    return Results.Created($"/s/{token}", new { url = $"https://files.example.test/s/{token}", share });
});

app.MapPost("/api/shares/{token}/download", (string token, DownloadShareRequest request) =>
{
    var share = shares.FirstOrDefault(item => item.Token == token);
    if (share is null || share.ExpiresAt < DateTimeOffset.UtcNow) return Results.NotFound();
    if (share.PasswordHash is not null && share.PasswordHash != Hash(request.Password ?? "")) return Results.Unauthorized();
    var file = files.First(item => item.Id == share.FileId);
    return Results.Ok(new { file.Name, downloadUrl = $"https://s3.example.test/download/{file.ObjectKey}?signature=demo" });
});

app.MapGet("/api/users/{userId}/quota", (string userId) =>
{
    var used = files.Where(file => file.OwnerId == userId).Sum(file => file.SizeBytes);
    return Results.Ok(new { used, quota = quotaBytes, remaining = quotaBytes - used });
});

app.Run();

static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

record Folder(string Id, string OwnerId, string? ParentId, string Name);
record FileObject(string Id, string OwnerId, string FolderId, string Name, long SizeBytes, string ObjectKey, DateTimeOffset CreatedAt);
record ShareLink(string Id, string FileId, string Token, DateTimeOffset ExpiresAt, string? PasswordHash);
record UploadSession(string Id, string ObjectKey, long SizeBytes, UploadMode Mode);
record FolderView(Folder Folder, IEnumerable<Folder> Folders, IEnumerable<FileObject> Files);
record CreateFolderRequest(string OwnerId, string? ParentId, string Name);
record PresignUploadRequest(string OwnerId, string FolderId, string FileName, long SizeBytes);
record PresignedUpload(UploadSession Session, string UploadUrl, DateTimeOffset ExpiresAt);
record CompleteUploadRequest(string OwnerId, string FolderId, string FileName, long SizeBytes, string ObjectKey);
record CreateShareRequest(string OwnerId, DateTimeOffset ExpiresAt, string? Password);
record DownloadShareRequest(string? Password);
enum UploadMode { SinglePart, Multipart }
