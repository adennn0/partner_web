using Microsoft.AspNetCore.SignalR;
using Partner.Application.Focus;

namespace Partner.Api.Focus;

public sealed class FocusRoomHub(IFocusRoomChatService chat) : Hub
{
    public async Task JoinRoom(Guid roomId)
    {
        var userId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(userId)) throw new HubException("Authentication is required.");
        _ = await chat.GetActiveSessionIdAsync(userId, roomId, Context.ConnectionAborted);
    }
}
