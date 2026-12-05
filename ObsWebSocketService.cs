using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Client OBS WebSocket v5 gọn nhẹ dùng System.Net.WebSockets.ClientWebSocket (không cần NuGet ngoài).
    /// </summary>
    public static class ObsWebSocketService
    {
        public static async Task<string> ExecuteAsync(
            string host,
            int port,
            string password,
            string action,
            string targetName,
            CancellationToken token = default)
        {
            string cleanHost = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            int cleanPort = port <= 0 ? 4455 : port;
            var uri = new Uri($"ws://{cleanHost}:{cleanPort}");

            using var ws = new ClientWebSocket();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            await ws.ConnectAsync(uri, timeoutCts.Token);

            // 1. Receive Hello (op = 0)
            var helloJson = await ReceiveMessageAsync(ws, timeoutCts.Token);
            using var helloDoc = JsonDocument.Parse(helloJson);
            var helloData = helloDoc.RootElement.GetProperty("d");

            string? authResponse = null;
            if (helloData.TryGetProperty("authentication", out var authElem) &&
                authElem.ValueKind == JsonValueKind.Object)
            {
                string salt = authElem.GetProperty("salt").GetString() ?? "";
                string challenge = authElem.GetProperty("challenge").GetString() ?? "";
                authResponse = ComputeObsAuth(password ?? "", salt, challenge);
            }

            // 2. Send Identify (op = 1)
            var identifyPayload = new Dictionary<string, object?>
            {
                ["op"] = 1,
                ["d"] = authResponse != null
                    ? new Dictionary<string, object?> { ["rpcVersion"] = 1, ["authentication"] = authResponse }
                    : new Dictionary<string, object?> { ["rpcVersion"] = 1 }
            };
            await SendJsonAsync(ws, identifyPayload, timeoutCts.Token);

            // 3. Receive Identified (op = 2)
            _ = await ReceiveMessageAsync(ws, timeoutCts.Token);

            // 4. Build Request (op = 6)
            string requestType;
            Dictionary<string, object?>? requestData = null;

            switch (action)
            {
                case "ToggleRecord":
                    requestType = "ToggleRecord";
                    break;
                case "SwitchScene":
                    requestType = "SetCurrentProgramScene";
                    requestData = new() { ["sceneName"] = targetName ?? "" };
                    break;
                case "MuteSource":
                    requestType = "ToggleInputMute";
                    requestData = new() { ["inputName"] = targetName ?? "" };
                    break;
                case "ToggleStream":
                default:
                    requestType = "ToggleStream";
                    break;
            }

            var reqPayload = new Dictionary<string, object?>
            {
                ["op"] = 6,
                ["d"] = new Dictionary<string, object?>
                {
                    ["requestType"] = requestType,
                    ["requestId"] = Guid.NewGuid().ToString("N"),
                    ["requestData"] = requestData
                }
            };
            await SendJsonAsync(ws, reqPayload, timeoutCts.Token);

            // 5. Read RequestResponse (op = 7)
            _ = await ReceiveMessageAsync(ws, timeoutCts.Token);
            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);

            return string.IsNullOrWhiteSpace(targetName) ? requestType : $"{requestType}: {targetName}";
        }

        private static string ComputeObsAuth(string password, string salt, string challenge)
        {
            using var sha = SHA256.Create();
            string secretHash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secretHash + challenge)));
        }

        private static async Task SendJsonAsync(ClientWebSocket ws, object payload, CancellationToken token)
        {
            string json = JsonSerializer.Serialize(payload);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await ws.SendAsync(bytes, WebSocketMessageType.Text, true, token);
        }

        private static async Task<string> ReceiveMessageAsync(ClientWebSocket ws, CancellationToken token)
        {
            var buffer = new byte[8192];
            var sb = new StringBuilder();
            while (true)
            {
                var res = await ws.ReceiveAsync(buffer, token);
                sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                if (res.EndOfMessage) break;
            }
            return sb.ToString();
        }
    }
}
