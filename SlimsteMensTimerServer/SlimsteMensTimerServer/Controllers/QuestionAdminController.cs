using System.Text;
using Microsoft.AspNetCore.Mvc;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

/// <summary>
/// Question management (admin page). Host machine only — also for reads, because the answers
/// must never reach the players' phones.
/// </summary>
[ApiController]
[Route("api/questions/bank")]
public class QuestionAdminController : ControllerBase
{
    private readonly CsvQuestionSource _source;

    public QuestionAdminController(CsvQuestionSource source) => _source = source;

    private static RoundState? ParseRound(string name) => name.ToLowerInvariant() switch
    {
        "round369" or "3-6-9" => RoundState.Round369,
        "opendeur" => RoundState.OpenDeur,
        "puzzel" => RoundState.Puzzel,
        "ingelijst" => RoundState.Ingelijst,
        "collectiefgeheugen" => RoundState.CollectiefGeheugen,
        "finale" => RoundState.Finale,
        _ => null,
    };

    private IActionResult? Guard(string round, out RoundState parsed)
    {
        parsed = default;
        if (!QuestionsController.IsHostMachine(HttpContext))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Alleen vanaf de hostcomputer." });
        var r = ParseRound(round);
        if (r is null) return NotFound(new { error = "Onbekende ronde." });
        parsed = r.Value;
        return null;
    }

    // GET /api/questions/bank/{round} — all questions of a round, with answers
    [HttpGet("{round}")]
    public IActionResult List(string round)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        var pool = _source.GetPool(r);
        return Ok(new { round = r.ToString(), total = pool.Total, unused = pool.Unused, questions = _source.List(r), skipped = _source.Skipped(r) });
    }

    public record DisableRequest(bool Disabled);

    // PUT /api/questions/bank/{round}/{key}/disabled
    [HttpPut("{round}/{key}/disabled")]
    public IActionResult SetDisabled(string round, string key, [FromBody] DisableRequest body)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        return _source.SetDisabled(r, key, body.Disabled) ? Ok(new { key, disabled = body.Disabled }) : NotFound();
    }

    public record ImportBody(string? Csv, string? Topics);

    // POST /api/questions/bank/{round}/import?commit=false (dry-run unless commit=true)
    // body: the CSV as plain text, or JSON {csv, topics} with an optional second file in the topics-file format
    [HttpPost("{round}/import")]
    [Consumes("text/plain", "text/csv", "application/octet-stream", "application/json")]
    public async Task<IActionResult> Import(string round, [FromQuery] bool commit = false)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        string csv;
        string? topics = null;
        if (Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true)
        {
            ImportBody? body;
            try { body = await Request.ReadFromJsonAsync<ImportBody>(); }
            catch (System.Text.Json.JsonException) { return BadRequest(new { error = "Invalid JSON" }); }
            csv = body?.Csv ?? "";
            topics = body?.Topics;
        }
        else
        {
            using var reader = new StreamReader(Request.Body, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false);
            csv = await reader.ReadToEndAsync();
        }
        if (csv.Length > 2_000_000 || (topics?.Length ?? 0) > 2_000_000) return StatusCode(StatusCodes.Status413PayloadTooLarge);

        string? file = null;
        ImportReport report;
        if (commit) (report, file) = _source.CommitImport(r, csv, topics);
        else report = _source.PreviewImport(r, csv, topics);

        return Ok(new
        {
            round = r.ToString(),
            committed = file is not null,
            file,
            accepted = report.Accepted,
            rejected = report.Rejected,
            fileErrors = report.FileErrors,
            fileWarnings = report.FileWarnings ?? [],
            rows = report.Rows.Select(x => new { line = x.Line, text = x.Text, ok = x.Ok, errors = x.Errors, warnings = x.Warnings, topics = x.Topics ?? [] }),
        });
    }

    public record QuestionBody(List<string>? Fields, List<List<string>>? Topics, string? Key);

    private static object ReportJson(RowReport r) =>
        new { ok = r.Ok, errors = r.Errors, warnings = r.Warnings };

    // POST /api/questions/bank/{round}/validate — live check of one question ({fields, topics, key?}); key = the question being edited
    [HttpPost("{round}/validate")]
    public IActionResult Validate(string round, [FromBody] QuestionBody body)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        return Ok(ReportJson(_source.ValidateOne(r, body.Fields ?? [], body.Topics?.Cast<IReadOnlyList<string>>().ToList(), body.Key)));
    }

    // POST /api/questions/bank/{round} — create one question
    [HttpPost("{round}")]
    public IActionResult Create(string round, [FromBody] QuestionBody body)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        var res = _source.Create(r, body.Fields ?? [], body.Topics?.Cast<IReadOnlyList<string>>().ToList());
        return res.Saved ? Ok(new { key = res.Key, report = ReportJson(res.Report) })
                         : UnprocessableEntity(new { report = ReportJson(res.Report) });
    }

    // PUT /api/questions/bank/{round}/{key} — replace one question (built-in: modified copy + original disabled)
    [HttpPut("{round}/{key}")]
    public IActionResult Update(string round, string key, [FromBody] QuestionBody body)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        try
        {
            var res = _source.Update(r, key, body.Fields ?? [], body.Topics?.Cast<IReadOnlyList<string>>().ToList());
            return res.Saved ? Ok(new { key = res.Key, report = ReportJson(res.Report) })
                             : UnprocessableEntity(new { report = ReportJson(res.Report) });
        }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    // DELETE /api/questions/bank/{round}/{key} — user questions only
    [HttpDelete("{round}/{key}")]
    public IActionResult Delete(string round, string key)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        return _source.Delete(r, key) ? Ok(new { deleted = true })
                                      : Conflict(new { error = "Alleen eigen vragen kunnen worden verwijderd (ingebouwde vragen kun je uitzetten)." });
    }

    // POST /api/questions/bank/{round}/reset-used — forget the "used" marks of this round
    [HttpPost("{round}/reset-used")]
    public IActionResult ResetUsed(string round)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        _source.ResetUsed(r);
        var pool = _source.GetPool(r);
        return Ok(new { reset = true, total = pool.Total, unused = pool.Unused });
    }

    // GET /api/questions/bank/{round}/export — CSV of all questions (seed + user), same format as the import
    [HttpGet("{round}/export")]
    public IActionResult Export(string round)
    {
        if (Guard(round, out var r) is { } denied) return denied;
        static string Esc(string f) => "\"" + f.Replace("\"", "\"\"") + "\"";
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", QuestionValidator.Header(r).Concat(QuestionValidator.TopicColumns(r)).Select(Esc)));
        foreach (var q in _source.List(r))
        {
            var fields = new List<string> { q.Text };
            if (r == RoundState.Puzzel)
                for (int g = 0; g < 3; g++) { fields.Add(q.Answers[g]); fields.AddRange(q.Concepts.Skip(g * 4).Take(4)); }
            else fields.AddRange(q.Answers);
            // topic column(s): one cell (Puzzel: one per group), tags separated by ";"
            for (int g = 0; g < QuestionValidator.TopicColumns(r).Length; g++)
                fields.Add(g < q.Topics.Count ? string.Join(";", q.Topics[g]) : "");
            sb.AppendLine(string.Join(",", fields.Select(Esc)));
        }
        return File(new UTF8Encoding(false).GetBytes(sb.ToString()), "text/csv; charset=utf-8",
                    $"{QuestionValidator.FileStem(r)}.csv");
    }
}
