using System;
using LANCommander.SDK.Models;
using LANCommander.SDK.Services;
using Xunit;

namespace LANCommander.SDK.Tests;

public class ChatSentTimeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-6)]
    [InlineData(2)]
    public void OlderMessagesKeepTheTimeTheyWereSent(int serverOffset)
    {
        // Sent at 9:06 UTC, in whatever zone the server claims
        var message = ChatClient.WithSentTime(new ChatMessage
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), UserName = "alex", Content = "hello",
            SentOn = new DateTimeOffset(2027, 1, 1, 9, 6, 0, TimeSpan.FromHours(serverOffset)),
        });

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 9, 6, 0, TimeSpan.Zero), message.SentOn);
        Assert.Equal("hello", message.Content);
    }
}
