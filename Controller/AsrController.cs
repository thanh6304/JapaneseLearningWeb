// Controllers/AsrController.cs
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.RegularExpressions;

namespace JapaneseLearningWeb.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class AsrController : ControllerBase
    {
        // ==== DI (tùy chọn): cắm dịch vụ transcribe thật (Whisper/Vosk/…)
        private readonly IAsrTranscriber? _transcriber;
        public AsrController(IAsrTranscriber? transcriber = null)
        {
            _transcriber = transcriber;
        }

        public record AsrResult(
            string transcript,
            int moraCount,
            string[] moraSeq,
            bool longVowel,
            int matchPercent
        );

        /// <summary>
        /// Nhận audio (webm/wav/m4a…) + câu mẫu (target). Trả về transcript + mora + trường âm + % khớp.
        /// </summary>
        [HttpPost("Assess")]
        [RequestSizeLimit(20_000_000)] // <= 20MB
        public async Task<IActionResult> Assess([FromForm] IFormFile audio, [FromForm] string? target, CancellationToken ct)
        {
            if (audio == null || audio.Length == 0)
                return BadRequest("No audio");

            // Đọc audio vào bộ nhớ (bạn có thể lưu ra file tạm nếu service yêu cầu đường dẫn)
            await using var ms = new MemoryStream();
            await audio.CopyToAsync(ms, ct);
            ms.Position = 0;

            string mime = string.IsNullOrWhiteSpace(audio.ContentType) ? "audio/webm" : audio.ContentType;

            // 1) TRANSCRIBE: gọi dịch vụ thật nếu có, nếu không trả demo để UI hoạt động
            string transcript;
            if (_transcriber != null)
            {
                try
                {
                    transcript = await _transcriber.TranscribeAsync(ms, mime, ct);
                }
                catch (OperationCanceledException)
                {
                    return StatusCode(504, "ASR timeout");
                }
                catch (Exception ex)
                {
                    return StatusCode(502, $"ASR engine error: {ex.Message}");
                }
            }
            else
            {
                // DEMO: không có engine → trả câu mẫu quen thuộc để bạn thấy UI chạy
                transcript = "おはようございます";
            }

            // 2) PHÂN TÍCH: mora, trường âm, % khớp
            var normRec = Ja.NormalizeJa(transcript);
            var hiraRec = Ja.ToHira(normRec);
            var moraSeg = Ja.MoraSegment(hiraRec);
            int moraCount = moraSeg.Count;
            bool longVowel = Ja.HasChoon(hiraRec);

            int matchPercent = 0;
            if (!string.IsNullOrWhiteSpace(target))
            {
                matchPercent = Ja.PercentMatch(normRec, target!);
            }

            var result = new AsrResult(
                transcript: transcript,
                moraCount: moraCount,
                moraSeq: moraSeg.ToArray(),
                longVowel: longVowel,
                matchPercent: matchPercent
            );

            return Ok(result);
        }

        // ===================== Japanese helpers =====================
        private static class Ja
        {
            // Katakana -> Hiragana
            public static string KataToHira(string s)
            {
                if (string.IsNullOrEmpty(s)) return s;
                var sb = new StringBuilder(s.Length);
                foreach (var ch in s)
                {
                    if (ch >= 'ァ' && ch <= 'ン')
                        sb.Append((char)(ch - 0x60));
                    else
                        sb.Append(ch);
                }
                return sb.ToString();
            }

            /// Chuẩn hoá: bỏ dấu câu/khoảng trắng, gộp dạng đơn giản, giữ ー
            public static string NormalizeJa(string? s)
            {
                if (string.IsNullOrWhiteSpace(s)) return string.Empty;
                var tmp = s.Normalize(NormalizationForm.FormC);
                tmp = Regex.Replace(tmp, "[！!。．\\.、，,？?・「」『』\\s]", "");
                // giữ ー (trường âm), bỏ ký tự lạ khác nếu muốn
                return tmp;
            }

            public static string ToHira(string s) => KataToHira(s);

            // Ước lượng mora: 
            // - mỗi âm tiết nguyên âm ~1 mora
            // - っ (sokuon), ん (moraic n) tính 1 mora
            // - ー (trường âm) tính thêm 1 mora độc lập
            // - small kana (ゃゅょぁぃぅぇぉ) gộp vào trước đó
            private static readonly HashSet<char> SmallHira = new(new[] { 'ゃ', 'ゅ', 'ょ', 'ぁ', 'ぃ', 'ぅ', 'ぇ', 'ぉ', 'ゎ', 'ゕ', 'ゖ' });

            public static List<string> MoraSegment(string hiraStr)
            {
                var chars = hiraStr.ToCharArray();
                var segs = new List<string>();
                for (int i = 0; i < chars.Length; i++)
                {
                    var c = chars[i];
                    if (c == 'っ' || c == 'ん' || c == 'ー')
                    {
                        segs.Add(c.ToString());
                        continue;
                    }
                    if (SmallHira.Contains(c))
                    {
                        if (segs.Count > 0)
                            segs[^1] += c;
                        else
                            segs.Add(c.ToString());
                        continue;
                    }
                    // ký tự thường: mở mora mới
                    segs.Add(c.ToString());
                }
                return segs;
            }

            public static bool HasChoon(string hiraStr)
            {
                if (string.IsNullOrEmpty(hiraStr)) return false;
                if (hiraStr.Contains('ー')) return true;
                // coi おう / えい như kéo dài (đơn giản hoá)
                return Regex.IsMatch(hiraStr, "(おう|えい)");
            }

            public static int PercentMatch(string recognizedNorm, string targetRaw)
            {
                var a = NormalizeJa(recognizedNorm);
                var b = NormalizeJa(targetRaw);
                if (a.Length == 0 || b.Length == 0) return 0;
                int same = 0, len = Math.Max(a.Length, b.Length);
                var m = Math.Min(a.Length, b.Length);
                for (int i = 0; i < m; i++)
                {
                    if (a[i] == b[i]) same++;
                }
                return (int)Math.Round(100.0 * same / len);
            }
        }
    }

    // ==== Interface trừu tượng cho dịch vụ ASR thật (tuỳ chọn) ====
    public interface IAsrTranscriber
    {
        /// <summary>
        /// Nhận stream audio + mimeType (ví dụ audio/webm, audio/wav), trả transcript tiếng Nhật (ja-JP).
        /// </summary>
        Task<string> TranscribeAsync(Stream audioStream, string mimeType, CancellationToken ct);
    }
}
