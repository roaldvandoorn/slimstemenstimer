using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Controllers;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Score correction by the host (Phase 15c): the refusals. No hub is needed for these.</summary>
public class ScoreCorrectionTests
{
    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());

    private async Task<(int? Status, int Score)> Correct(string remoteIp, int newScore)
    {
        var session = _store.CreateSession();
        var player = _store.AddPlayer(session.Id, "A").Player!;
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        http.Connection.LocalIpAddress = IPAddress.Parse("192.168.1.10");

        var controller = new PlayersController(_store, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        var result = await controller.CorrectScore(session.Id, player.Id, new UpdateScoreRequest(newScore));
        return ((result as ObjectResult)?.StatusCode, player.Score);
    }

    [Fact]
    public async Task FromAnotherDevice_Forbidden()
        => Assert.Equal((403, 60), await Correct("192.168.1.55", 100));

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public async Task OutOfLimits_BadRequest(int score)
        => Assert.Equal((400, 60), await Correct("127.0.0.1", score));
}
