using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LANCommander.SDK.Models;
using Microsoft.Extensions.Logging;

namespace LANCommander.Launcher.ViewModels;

/// <summary>
/// One conversation with everyone on the server, for a skin that keeps chat on the main screen. The server has no such
/// thing: this is the ordinary thread between all its users. Every launcher finds the same one, because the server
/// keeps one thread for the same people, and it also shows up in the launchers of those without the skin.
/// </summary>
public partial class ChatWindowViewModel
{
    /// <summary>How long the list of users is trusted. Someone new means a new thread, now with them in it.</summary>
    private static readonly TimeSpan UsersAge = TimeSpan.FromSeconds(30);

    private HashSet<Guid> _everyone = [];
    private DateTime _everyoneAt;
    private bool _isRoomOpen;
    private bool _isRoomOnShow;

    /// <summary>The thread with everyone, or null while nobody has said anything yet.</summary>
    [ObservableProperty]
    private ChatThreadViewModel? _room;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendToRoomCommand))]
    private string _roomInput = string.Empty;

    /// <summary>How many people the room reaches, this user included.</summary>
    [ObservableProperty]
    private int _roomPeople;

    /// <summary>Why the last message didn't go out.</summary>
    [ObservableProperty]
    private string? _roomProblem;

    /// <summary>What was said since the launcher started, before someone new signed up and the thread was replaced.</summary>
    public ObservableCollection<ChatMessageGroup> EarlierInRoom { get; } = [];

    /// <summary>Whether the room is in front of the user, so that what arrives in it is read.</summary>
    public bool IsRoomOnShow
    {
        get => _isRoomOnShow;
        set
        {
            if (_isRoomOnShow == value)
                return;

            _isRoomOnShow = value;

            if (value && Room is { HasUnread: true } room)
                _ = MarkThreadReadAsync(room);
        }
    }

    private bool IsInRoom(ChatThread thread) => Room?.Thread.Id == thread.Id;

    /// <summary>Looks for the room now, and again whenever the threads change.</summary>
    public async Task OpenRoomAsync()
    {
        _isRoomOpen = true;

        await LoadThreadsAsync();
        await FollowRoomAsync();
    }

    private async Task FollowRoomAsync()
    {
        if (!_isRoomOpen)
            return;

        try
        {
            await JoinRoomAsync(start: false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not open the chat with everyone");
        }
    }

    /// <param name="start">Whether to start the thread if there is none. That puts it in everyone's list, so only to say something.</param>
    private async Task JoinRoomAsync(bool start)
    {
        if (_chatClient == null)
            return;

        if (DateTime.UtcNow - _everyoneAt > UsersAge)
        {
            var users = await _chatClient.GetUsersAsync();

            _everyone = users.Select(u => u.Id).Append(GetCurrentUserId()).Where(id => id != Guid.Empty).ToHashSet();
            _everyoneAt = DateTime.UtcNow;
        }

        await Dispatcher.UIThread.InvokeAsync(() => RoomPeople = _everyone.Count);

        // Most recently active first, as the server chooses too
        ChatThreadViewModel? Find() => Threads.FirstOrDefault(t =>
            string.IsNullOrEmpty(t.Thread.Name) && _everyone.SetEquals(t.Thread.Participants.Select(p => p.Id)));

        var room = await Dispatcher.UIThread.InvokeAsync(Find);

        if (room == null && start && _everyone.Count > 1)
        {
            var id = await _chatClient.StartThreadAsync(_everyone.Select(u => u.ToString()).ToList());

            if (id != Guid.Empty)
            {
                await LoadThreadsAsync(force: true);

                room = await Dispatcher.UIThread.InvokeAsync(() => Threads.FirstOrDefault(t => t.Thread.Id == id));
            }
        }

        if (room == null)
            return;

        await Dispatcher.UIThread.InvokeAsync(() => EnterRoom(room));
        await LoadThreadMessagesAsync(room);
    }

    private void EnterRoom(ChatThreadViewModel room)
    {
        if (ReferenceEquals(Room, room))
            return;

        // A reload brings the same thread in a new object, with its messages still to come
        if (Room is { } last && last.Thread.Id != room.Thread.Id)
            foreach (var group in last.MessageGroups)
                EarlierInRoom.Add(group);

        Room = room;

        if (IsRoomOnShow && room.HasUnread)
            _ = MarkThreadReadAsync(room);
    }

    [RelayCommand(CanExecute = nameof(CanSendToRoom))]
    private async Task SendToRoomAsync()
    {
        if (_chatClient == null)
            return;

        var text = RoomInput.Trim();

        RoomInput = string.Empty;
        RoomProblem = null;

        try
        {
            await JoinRoomAsync(start: true);

            if (Room == null)
                throw new InvalidOperationException("There is no one else to chat with");

            await _chatClient.SendMessageAsync(Room.Thread.Id, text);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send a message to everyone");

            RoomProblem = _everyone.Count == 1 ? "Nobody else has an account on this server yet." : "That didn't send. Try again.";

            // Unless they went on typing
            if (string.IsNullOrEmpty(RoomInput))
                RoomInput = text;
        }
    }

    private bool CanSendToRoom() => !string.IsNullOrWhiteSpace(RoomInput);

#if DEBUG
    internal void SeedRoomFixture(ChatThread thread, int people)
    {
        Room = WrapThread(thread);
        RoomPeople = people;
    }
#endif
}
