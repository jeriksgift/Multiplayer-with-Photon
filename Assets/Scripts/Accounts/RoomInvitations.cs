using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Photon.Pun;
using Unity.Services.Friends;
using Unity.Services.Friends.Notifications;
using UnityEngine;

[Serializable, UnityEngine.Scripting.Preserve]
public sealed class RoomInvite
{
    public string kind;
    public string room;
    public string region;
    public string version;
    public long expires;
    [NonSerialized] public string sender;
}

public sealed class RoomInvitations : MonoBehaviour
{
    public static RoomInvitations Instance { get; private set; }
    public event Action Changed;
    public readonly Dictionary<string, RoomInvite> Inbox = new();
    public bool Ready { get; private set; }
    public string Status { get; private set; } = "Connecting to friends...";
    private bool initializing;
    private float nextAttempt;

    private void Awake() { Instance = this; }
    private async void Update()
    {
        var account = AccountSession.Instance;
        if (!account || !account.IsReady)
        {
            if (Ready) { FriendsService.Instance.MessageReceived -= Receive; Ready = false; Inbox.Clear(); Changed?.Invoke(); }
            return;
        }
        if (initializing || Ready || Time.unscaledTime < nextAttempt) return;
        initializing = true;
        string id = account.PlayerId;
        try
        {
            await FriendsService.Instance.InitializeAsync();
            if (!this || !account.IsReady || account.PlayerId != id) return;
            FriendsService.Instance.MessageReceived += Receive;
            Ready = true;
            Status = string.Empty;
            Changed?.Invoke();
        }
        catch (Exception) { Status = "Friends connection unavailable. Retrying..."; }
        finally { initializing = false; nextAttempt = Time.unscaledTime + 15f; }
    }

    public async Task SendAsync(string friendId)
    {
        if (!Ready) throw new InvalidOperationException(Status);
        var room = PhotonNetwork.CurrentRoom;
        if (room == null || !room.IsOpen || (room.MaxPlayers > 0 && room.PlayerCount >= room.MaxPlayers))
            throw new InvalidOperationException("Join an open room with a free slot first.");
        await FriendsService.Instance.MessageAsync(friendId, new RoomInvite {
            kind = "toys-room-invite-v1", room = room.Name, region = PhotonNetwork.CloudRegion,
            version = PhotonNetwork.GameVersion, expires = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()
        });
    }

    private void Receive(IMessageReceivedEvent message)
    {
        try
        {
            var invite = message.GetAs<RoomInvite>();
            if (invite.kind != "toys-room-invite-v1" || string.IsNullOrWhiteSpace(invite.room) || invite.room.Length > 255 ||
                invite.version != PhotonNetwork.GameVersion || invite.expires <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ||
                invite.expires > DateTimeOffset.UtcNow.AddMinutes(6).ToUnixTimeSeconds() ||
                !FriendsService.Instance.Friends.Any(f => f.Member.Id == message.UserId)) return;
            invite.sender = message.UserId;
            Inbox[message.UserId] = invite;
            while (Inbox.Count > 20) Inbox.Remove(Inbox.Keys.First());
            Changed?.Invoke();
        }
        catch (Exception) { /* Other Friends messages are not room invitations. */ }
    }

    public void Dismiss(string sender) { Inbox.Remove(sender); Changed?.Invoke(); }
    public string SenderName(string id) => FriendsService.Instance.Friends.FirstOrDefault(f => f.Member.Id == id)?.Member.Profile?.Name ?? "Friend";
    private void OnDestroy()
    {
        if (Ready) FriendsService.Instance.MessageReceived -= Receive;
        if (Instance == this) Instance = null;
    }
}
