namespace Nextxch.LiteWebmail.Models;

public sealed record PublicConfigDto(
    string BrandTitle,
    string DefaultLanguage,
    bool EnableCustomServerInput,
    int MaxAttachmentMb,
    bool ShowPoweredBy,
    string Version);

public sealed record LoginRequestDto(
    string Email,
    string Password,
    string? CustomImapHost = null,
    int? CustomImapPort = null,
    string? CustomSmtpHost = null,
    int? CustomSmtpPort = null);

public sealed record LoginResponseDto(
    string Token,
    string Email,
    string BrandTitle,
    int MaxAttachmentMb,
    long? QuotaUsedBytes,
    long? QuotaLimitBytes);

public sealed record SessionInfoDto(
    string Email,
    string BrandTitle,
    int MaxAttachmentMb,
    long? QuotaUsedBytes,
    long? QuotaLimitBytes);

public sealed record FolderDto(
    string FullName,
    string Name,
    string Role,
    int UnreadCount,
    int TotalCount,
    bool CanSelect,
    int Depth,
    bool IsSubscribed = true,
    string Delimiter = "/");

public sealed record AddressDto(
    string Name,
    string Address);

public sealed record MessageSummaryDto(
    uint Uid,
    string Folder,
    string Subject,
    string FromName,
    string FromAddress,
    string ToSummary,
    DateTimeOffset DateUtc,
    long SizeBytes,
    bool IsSeen,
    bool IsFlagged,
    bool IsAnswered,
    bool HasAttachments);

public sealed record MessageListResponseDto(
    string Folder,
    int Page,
    int PageSize,
    int TotalCount,
    string Query,
    string Filter,
    IReadOnlyList<MessageSummaryDto> Messages,
    string Scope = "headers");

public sealed record AttachmentDto(
    int Index,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record MessageDetailDto(
    uint Uid,
    string Folder,
    string MessageId,
    string Subject,
    string FromName,
    string FromAddress,
    IReadOnlyList<AddressDto> To,
    IReadOnlyList<AddressDto> Cc,
    IReadOnlyList<AddressDto> ReplyTo,
    DateTimeOffset DateUtc,
    long SizeBytes,
    bool IsSeen,
    bool IsFlagged,
    bool IsAnswered,
    string HtmlBody,
    string TextBody,
    bool HasRemoteImages,
    bool RemoteImagesLoaded,
    IReadOnlyList<AttachmentDto> Attachments,
    string KeyHeaders);

public sealed record BulkFlagsDto(
    string Folder,
    uint[] Uids,
    bool? Seen = null,
    bool? Flagged = null);

public sealed record MoveMessagesDto(
    string Folder,
    uint[] Uids,
    string TargetFolder);

public sealed record BulkDeleteDto(
    string Folder,
    uint[] Uids,
    bool Permanent = false,
    string? TrashFolder = null);

public sealed record FolderSubscriptionDto(
    string FullName,
    bool Subscribed);

public sealed record FolderCreateDto(
    string Name,
    string? ParentFolder = null);

public sealed record FolderRenameDto(
    string FullName,
    string NewName);

public sealed record FolderActionDto(
    string FullName);

public sealed record SendResultDto(
    bool Ok,
    bool SavedAsDraft,
    uint? SavedUid,
    string? Warning = null,
    string? SavedFolder = null);

public sealed record MailboxEventDto(
    string Reason,
    string Folder,
    int? NewCount = null,
    int? TotalCount = null);
