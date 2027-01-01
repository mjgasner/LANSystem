using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using LANCommander.Launcher.Tests.Helpers;
using LANCommander.Launcher.ViewModels;
using LANCommander.SDK.Models;
using Xunit;

namespace LANCommander.Launcher.Tests.Tests;

/// <summary>The one conversation with everyone that a skin keeps on its main screen.</summary>
public sealed class ChatRoomTests
{
    private readonly FakeChatClient _client = new();
    private readonly List<User> _users = [new() { Id = Guid.NewGuid(), UserName = "alex" }, new() { Id = Guid.NewGuid(), UserName = "jordan" }];

    private async Task<ChatWindowViewModel> OpenAsync()
    {
        _client.Users = () => Task.FromResult<IEnumerable<User>>(_users.ToList());
        _client.StartThread = () => Task.FromResult(AddRoom());

        var chat = new ChatWindowViewModel(_client.BuildServices());

        await chat.InitializeAsync();
        await chat.OpenRoomAsync();

        return chat;
    }

    private Guid AddRoom()
    {
        var id = _client.AddThread();
        _client.Participants[id] = _users.ToList();

        return id;
    }

    private static ChatMessage Message(string text) => new() { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), UserName = "alex", SentOn = DateTimeOffset.UtcNow, Content = text };

    [AvaloniaFact]
    public async Task LookingAtTheRoomStartsNothing()
    {
        using var chat = await OpenAsync();

        Assert.Null(chat.Room);
        Assert.Equal(2, chat.RoomPeople);
        Assert.Empty(_client.StartedWith);
    }

    [AvaloniaFact]
    public async Task TheFirstMessageStartsItWithEveryone()
    {
        using var chat = await OpenAsync();

        chat.RoomInput = " hello ";
        await chat.SendToRoomCommand.ExecuteAsync(null);

        Assert.Equal(_users.Select(u => u.Id.ToString()).Order(), _client.StartedWith.Order());
        Assert.Equal((chat.Room!.Thread.Id, "hello"), Assert.Single(_client.Sent));
        Assert.Empty(chat.RoomInput);

        // And the next goes to the same one
        _client.StartedWith.Clear();
        chat.RoomInput = "again";
        await chat.SendToRoomCommand.ExecuteAsync(null);

        Assert.Empty(_client.StartedWith);
        Assert.Equal(2, _client.Sent.Count);
    }

    [AvaloniaFact]
    public async Task AnExistingRoomIsFoundAndAPrivateChatIsNot()
    {
        var pair = _client.AddThread();
        _client.Participants[pair] = [_users[0]];
        var room = AddRoom();

        using var chat = await OpenAsync();

        Assert.Equal(room, chat.Room?.Thread.Id);
    }

    [AvaloniaFact]
    public async Task SomeoneNewBringsANewThreadAndWhatWasSaidStays()
    {
        var first = AddRoom();
        using var chat = await OpenAsync();

        await _client.ReceiveMessageAsync(first, Message("before"));
        _users.Add(new User { Id = Guid.NewGuid(), UserName = "sam" });
        _client.Announce(new ChatThread { Id = Guid.NewGuid(), Name = string.Empty, Participants = _users.ToList() });

        for (var i = 0; i < 20 && chat.Room?.Thread.Id == first; i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.NotEqual(first, chat.Room?.Thread.Id);
        Assert.Equal(3, chat.RoomPeople);
        Assert.Equal("before", chat.EarlierInRoom.Single().Messages.Single().Content);
    }

    [AvaloniaFact]
    public async Task MessagesAreReadOnlyWhileTheRoomIsOnShow()
    {
        var room = AddRoom();
        using var chat = await OpenAsync();

        await _client.ReceiveMessageAsync(room, Message("one"));
        Assert.Equal(1, chat.TotalUnreadCount);

        chat.IsRoomOnShow = true;
        Assert.Equal(0, chat.TotalUnreadCount);

        await _client.ReceiveMessageAsync(room, Message("two"));
        Assert.Equal(0, chat.TotalUnreadCount);
    }

    [AvaloniaFact]
    public async Task AMessageThatFailsComesBack()
    {
        using var chat = await OpenAsync();

        _client.StartThread = () => Task.FromResult(Guid.Empty);
        chat.RoomInput = "hello";
        await chat.SendToRoomCommand.ExecuteAsync(null);

        Assert.Equal("hello", chat.RoomInput);
        Assert.NotNull(chat.RoomProblem);
        Assert.Empty(_client.Sent);
    }
}
