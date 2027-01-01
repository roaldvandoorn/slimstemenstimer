using Microsoft.AspNetCore.Mvc;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

/// <summary>Attribution of the pictures of De Galerij (CC BY and CC BY-SA ask for it).</summary>
[ApiController]
[Route("api/gallery")]
public class GalleryController : ControllerBase
{
    private readonly CsvQuestionSource _questions;

    public GalleryController(CsvQuestionSource questions) => _questions = questions;

    // GET /api/gallery/credits — names the pictures, so the page only loads it on request
    [HttpGet("credits")]
    public IActionResult Credits() => Ok(_questions.PictureCredits);
}
