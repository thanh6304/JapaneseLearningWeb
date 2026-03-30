using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Text;

namespace JapaneseLearningWeb.Services
{
    public class OpenRouterQwenService
    {
        private readonly HttpClient _httpClient;

        public OpenRouterQwenService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> AskAsync(string prompt)
        {
            var endpoint = "https://openrouter.ai/api/v1/chat/completions";

            // 🔥 Lấy từ .env
            var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            var modelName = Environment.GetEnvironmentVariable("OPENROUTER_MODEL");

            // 🚨 Check tránh lỗi
            if (string.IsNullOrEmpty(apiKey))
            {
                return "[Lỗi] OPENROUTER_API_KEY bị null. Kiểm tra file .env!";
            }

            if (string.IsNullOrEmpty(modelName))
            {
                modelName = "mistralai/mistral-7b-instruct"; // fallback
            }

            // 🔥 Payload chuẩn
            var payload = new
            {
                model = modelName,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                temperature = 0.7
            };

            var request = new HttpRequestMessage(HttpMethod.Post, endpoint);

            // 🔥 HEADER QUAN TRỌNG (fix 401)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            // 🔥 OpenRouter yêu cầu
            request.Headers.Add("HTTP-Referer", "http://localhost:5095");
            request.Headers.Add("X-Title", "JapaneseLearningWeb");

            request.Content = new StringContent(
                JsonConvert.SerializeObject(payload),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.SendAsync(request);
            var result = await response.Content.ReadAsStringAsync();

            // 🚨 Handle lỗi API
            if (!response.IsSuccessStatusCode)
            {
                return $"[Lỗi API] {response.StatusCode} - {response.ReasonPhrase}\n{result}";
            }

            // 🔥 Parse JSON
            dynamic json = JsonConvert.DeserializeObject(result);

            return json.choices[0].message.content;
        }
    }
}