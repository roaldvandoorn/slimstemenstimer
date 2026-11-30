using Microsoft.AspNetCore.Mvc;
using QRCoder;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

[ApiController]
public class QrController : ControllerBase
{
    private readonly SessionStore _store;
    private readonly IpAddressHelper _ipHelper;

    public QrController(SessionStore store, IpAddressHelper ipHelper)
    {
        _store = store;
        _ipHelper = ipHelper;
    }

    // GET /api/sessions/{sessionId}/qr  — join QR for a specific session
    [HttpGet("api/sessions/{sessionId}/qr")]
    public IActionResult GetSessionQrCode(string sessionId)
    {
        if (_store.GetSession(sessionId) is null) return NotFound();
        var joinUrl = _ipHelper.BuildJoinUrl(sessionId);
        return File(GeneratePng(joinUrl), "image/png");
    }

    private static byte[] GeneratePng(string content)
    {
        using var qrGenerator = new QRCodeGenerator();
        var qrData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new PngByteQRCode(qrData);
        return qrCode.GetGraphic(pixelsPerModule: 10);
    }
}
