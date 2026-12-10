using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using QuanLyChamCong.Models;

namespace QuanLyChamCongServer
{
    public static class JsonTcpHelper
    {
        public const int MaxMessageSize = 5 * 1024 * 1024; // 5 MB

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static async Task<RequestPacket?> ReadRequestAsync(
            NetworkStream stream,
            CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(
                stream,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 4096,
                leaveOpen: true);

            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(line))
                return null;

            if (Encoding.UTF8.GetByteCount(line) > MaxMessageSize)
                throw new InvalidDataException("Request vượt quá giới hạn 5 MB.");

            return JsonSerializer.Deserialize<RequestPacket>(line.TrimEnd('\r'), JsonOptions);
        }

        public static async Task WriteResponseAsync(
            NetworkStream stream,
            ResponsePacket response,
            CancellationToken cancellationToken)
        {
            string json = JsonSerializer.Serialize(response, JsonOptions);
            byte[] data = Encoding.UTF8.GetBytes(json + "\n");

            if (data.Length > MaxMessageSize)
                throw new InvalidDataException("Response vượt quá giới hạn 5 MB.");

            await stream.WriteAsync(data, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
