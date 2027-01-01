using System.Net;
using Microsoft.AspNetCore.Mvc;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

/// <summary>Status of the internal question bank (lobby hint) and the host-only reset.</summary>
[ApiController]
[Route("api/questions")]
public class QuestionsController : ControllerBase
{
    // Number of questions a game needs per round (Open Deur / Puzzel / Ingelijst: one per player)
    private const int Round369Needed = 15;
    private const int FinaleNeeded   = 5;

    private readonly IQuestionSource _questions;

    public QuestionsController(IQuestionSource questions) => _questions = questions;

    // GET /api/questions/status?players=4
    [HttpGet("status")]
    public IActionResult Status([FromQuery] int players = 3)
    {
        players = Math.Clamp(players, 3, 8);
        var rounds = new (RoundState Round, string Name, int Needed)[]
        {
            (RoundState.Round369,  "3-6-9",     Round369Needed),
            (RoundState.OpenDeur,  "Open Deur", players),
            (RoundState.Puzzel,    "Puzzel",    players),
            (RoundState.Ingelijst, "Ingelijst", players),
            (RoundState.Galerij,   "De Galerij", players),
            (RoundState.CollectiefGeheugen, "Collectief Geheugen", players),
            (RoundState.Finale,    "Finale",    FinaleNeeded),
        };

        return Ok(new
        {
            available  = _questions.IsAvailable,
            persistent = _questions.IsPersistent,
            isLocal    = IsHostMachine(HttpContext),
            rounds = rounds.Select(r =>
            {
                var pool = _questions.GetPool(r.Round);
                return new
                {
                    round  = r.Round.ToString(),
                    name   = r.Name,
                    total  = pool.Total,
                    unused = pool.Unused,
                    needed = r.Needed,
                    low    = pool.Unused < r.Needed
                };
            })
        });
    }

    // POST /api/questions/reset — host machine only: forget which questions have been used
    [HttpPost("reset")]
    public IActionResult Reset()
    {
        if (!IsHostMachine(HttpContext))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { error = "Alleen vanaf de hostcomputer." });

        _questions.ResetUsed();
        return Ok(new { reset = true });
    }

    // The request comes from this machine itself (localhost or the machine's own LAN address)
    internal static bool IsHostMachine(HttpContext http)
    {
        var remote = http.Connection.RemoteIpAddress;
        if (remote is null) return false;
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        if (IPAddress.IsLoopback(remote)) return true;

        var local = http.Connection.LocalIpAddress;
        if (local is null) return false;
        if (local.IsIPv4MappedToIPv6) local = local.MapToIPv4();
        return remote.Equals(local);
    }
}
