using JapaneseLearningWeb.Models;
using JapaneseLearningWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseLearningWeb.Controllers
{
    [Route("api/ai")]
    [ApiController]
    public class AIController : ControllerBase
    {
        private readonly OpenRouterQwenService _qwen;

        public AIController(OpenRouterQwenService qwen)
        {
            _qwen = qwen;
        }

        [HttpPost("translate")]
        public async Task<IActionResult> Translate([FromBody] TranslateRequest req)
        {
            try
            {
                var fullPrompt = $"Dịch câu sau từ tiếng Nhật sang tiếng Việt và giải thích nếu có:\n{req.Input}";
                var output = await _qwen.AskAsync(fullPrompt);
                return Ok(new { translation = output });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Lỗi khi gọi AI: {ex.Message}");
            }
        }
    }
}



