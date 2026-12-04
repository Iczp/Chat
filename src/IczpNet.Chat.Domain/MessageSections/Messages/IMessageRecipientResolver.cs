using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.CommandPayloads;

namespace IczpNet.Chat.MessageSections.Messages;

public interface IMessageRecipientResolver
{
    Task<Dictionary<string, List<CommandPayload.ScopeUnit>>> ResolveOnlineAsync(
        SendMessageToClientDistributedEto notification, CancellationToken cancellationToken = default);
}
