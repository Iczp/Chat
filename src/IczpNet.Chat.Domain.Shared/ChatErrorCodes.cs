namespace IczpNet.Chat;

public static class ChatErrorCodes
{
    //Add your business exception error codes here...
    public static class Security
    {
        /// <summary>
        /// 消息中包含被平台安全中心拦截的违规外部链接
        /// </summary>
        public const string MessageContainsProhibitedUrl = "Chat:Security:0001";
    }

    public static class Blobs
    {
        public const string FileEmpty = "Chat:Blobs:0001";
        public const string FileSizeExceeded = "Chat:Blobs:0002";
        public const string FileTypeNotAllowed = "Chat:Blobs:0003";
        public const string FileHeaderMismatch = "Chat:Blobs:0004";
        public const string InvalidMediaMetadata = "Chat:Blobs:0005";
        public const string AttachmentNotFoundOrForbidden = "Chat:Blobs:0006";
        public const string AttachmentAlreadyBound = "Chat:Blobs:0007";
        public const string AccessDenied = "Chat:Blobs:0008";
        public const string InvalidSignature = "Chat:Blobs:0009";
    }

    public static class TemplateMessages
    {
        public const string TemplateNotFound = "Chat:Template:NotFound";
        public const string TemplateForbidden = "Chat:Template:Forbidden";
        public const string TemplateDisabled = "Chat:Template:Disabled";
        public const string TemplateVersionNotPublished = "Chat:Template:VersionNotPublished";
        public const string TemplateConcurrencyConflict = "Chat:Template:ConcurrencyConflict";
        public const string TemplateSchemaUnsupported = "Chat:Template:SchemaUnsupported";
        public const string TemplateDefinitionInvalid = "Chat:Template:DefinitionInvalid";
        public const string TemplateDataInvalid = "Chat:Template:DataInvalid";
        public const string TemplatePayloadTooLarge = "Chat:Template:PayloadTooLarge";
    }

    public static class Licenses
    {
        public const string Unlicensed = "Chat:License:0001";
        public const string InvalidSignature = "Chat:License:0002";
        public const string BindingMismatch = "Chat:License:0003";
        public const string SequenceRollback = "Chat:License:0004";
        public const string ClockTampered = "Chat:License:0005";
        public const string IntegrityTampered = "Chat:License:0006";
        public const string Expired = "Chat:License:0007";
        public const string GraceReadOnly = "Chat:License:0008";
        public const string MaxUsersExceeded = "Chat:License:0009";
        public const string MaxShopWaitersExceeded = "Chat:License:0010";
        public const string MaxRobotsExceeded = "Chat:License:0011";
        public const string AnonymousNotAllowed = "Chat:License:0012";
        public const string MaxOnlineUsersExceeded = "Chat:License:0013";
        public const string MaxDevicesPerUserExceeded = "Chat:License:0014";
        public const string MaxOnlineConnectionsExceeded = "Chat:License:0015";
        public const string FeatureDisabled = "Chat:License:0016";
    }
}
