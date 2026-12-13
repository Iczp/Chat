using IczpNet.Chat.Calls;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

public class CallRecordingModel_Tests : ChatTestBase<MessageQueryReviewTestModule>
{
    [Fact]
    public async Task Recording_claims_consent_replays_and_playback_audit_have_database_constraints()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var recording = db.Model.FindEntityType(typeof(CallRecording));
            var consent = db.Model.FindEntityType(typeof(CallRecordingConsent));
            var grant = db.Model.FindEntityType(typeof(CallRecordingPlaybackGrant));
            Assert.NotNull(recording);
            Assert.NotNull(consent);
            Assert.NotNull(grant);
            var rowVersion = recording.FindProperty(nameof(CallRecording.RowVersion));
            Assert.NotNull(rowVersion);
            Assert.True(rowVersion.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, rowVersion.ValueGenerated);
            Assert.Contains(recording.GetIndexes(), index => index.IsUnique && index.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(CallRecording.CallId), nameof(CallRecording.RoomEpoch), nameof(CallRecording.RecordingSeq)]));
            Assert.Contains(consent.GetIndexes(), index => index.IsUnique && index.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(CallRecordingConsent.CallId), nameof(CallRecordingConsent.RoomEpoch),
                    nameof(CallRecordingConsent.CallParticipantId), nameof(CallRecordingConsent.RequestId)]));
            Assert.Contains(grant.GetIndexes(), index => index.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(CallRecordingPlaybackGrant.CallRecordingId), nameof(CallRecordingPlaybackGrant.IssuedAtUtc)]));
            Assert.Equal(recording, Assert.Single(grant.GetForeignKeys()).PrincipalEntityType);
            Assert.Equal(0, grant.GetProperties().Count(p => p.ClrType == typeof(string)));
        });
    }
}
