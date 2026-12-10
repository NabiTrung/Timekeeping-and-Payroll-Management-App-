using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace QuanLyChamCongServer
{
    public sealed class SessionInfo
    {
        public string Token { get; init; } = string.Empty;
        public string MaNV { get; init; } = string.Empty;
        public string Ten { get; init; } = string.Empty;
        public string ChucVu { get; init; } = "NhanVien";
        public DateTime CreatedAt { get; init; }
    }

    public static class SessionManager
    {
        private static readonly ConcurrentDictionary<string, SessionInfo> Sessions = new();

        public static int ActiveSessionCount => Sessions.Count;

        public static string TaoSession(string maNV, string ten, string chucVu)
        {
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            Sessions[token] = new SessionInfo
            {
                Token = token,
                MaNV = maNV,
                Ten = ten,
                ChucVu = chucVu,
                CreatedAt = DateTime.Now
            };
            return token;
        }

        public static bool KiemTraSession(string? token, out SessionInfo session)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                session = null!;
                return false;
            }

            return Sessions.TryGetValue(token.Trim(), out session!);
        }

        public static bool XoaSession(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return false;

            return Sessions.TryRemove(token.Trim(), out _);
        }

        public static void XoaTatCaSession()
        {
            Sessions.Clear();
        }
    }
}
