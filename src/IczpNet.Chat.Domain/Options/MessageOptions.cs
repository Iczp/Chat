using Microsoft.Extensions.Caching.Distributed;
using System;

namespace IczpNet.Chat.Options;

public class MessageOptions
{
    // Enable only after the MessageChange schema has been deployed.
    public bool ChangeSyncEnabled { get; set; }
    public bool DurableRealtimeDispatchEnabled { get; set; }
    public bool DurableCallCenterDispatchEnabled { get; set; }
    public bool DurableDeveloperDispatchEnabled { get; set; }
    // Enable only when every host allocates the latest-state projections.
    public bool ChangeSyncV2Enabled { get; set; }
    // Enable only after Chat_Message.Id IDENTITY is removed and EF mapping uses ValueGeneratedNever.
    public bool UseSnowflakeMessageId { get; set; }
    public string MessageIdMode { get; set; } = "Snowflake";
    public bool EnableAsyncHotWindow { get; set; }
    public int StreamPartitionCount { get; set; } = 16;
    public bool DisableSendPreLock { get; set; }
    public string ChangeSyncV2Generation { get; set; } = "1";
    public int ReadCacheBatchSize { get; set; } = 128;
    public int ReadCacheMaxBatches { get; set; } = 4;
    public TimeSpan ReadCacheExpiration { get; set; } = TimeSpan.FromMinutes(5);

    public string OutputTempPath { get; set; } = "/media_temp";

    public DistributedCacheEntryOptions CacheOptions { get; set; } = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
    };

    public VideoOptions VideoSetting { get; set; } = new VideoOptions();

    public AudioOptions AudioSetting { get; set; } = new AudioOptions();

    public ImageOptions ImageSetting { get; set; } = new ImageOptions();

    public class VideoOptions
    {
        /// <summary>
        /// 是否生成视频快照
        /// </summary>
        public bool IsGenerateSnapshot { get; set; } = true;
        /// <summary>
        /// 
        /// </summary>
        public int ImgCaptureSeconds { get; set; } = 0;
        /// <summary>
        /// 
        /// </summary>
        public (int Width, int Height) ImgSnapshotSize { get; set; } = (-1, -1);
        /// <summary>
        /// 
        /// </summary>
        public (int Width, int Height) GifSnapshotSize { get; set; } = (240, 160);
        /// <summary>
        /// 
        /// </summary>
        public int GifSeconds { get; set; } = 5;

        /// <summary>
        /// 快照略缩图大小
        /// </summary>
        public int SnapshotThumbnailSize { get; set; } = 160;

        /// <summary>
        /// 单视频最大字节数（默认 200 MB）
        /// </summary>
        public long MaxFileSize { get; set; } = 200L * 1024 * 1024;

        /// <summary>
        /// 视频封面图最大字节数（默认 5 MB）
        /// </summary>
        public long MaxSnapshotSize { get; set; } = 5L * 1024 * 1024;

    }

    public class ImageOptions
    {
        /// <summary>
        /// 略缩图大小
        /// </summary>
        public int ThumbnailSize { get; set; } = 160;

        /// <summary>
        /// 大图大小
        /// </summary>
        public int BigSize { get; set; } = 1080;

    }

    public class AudioOptions
    {
    }



}
