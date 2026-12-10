
using System.Net;
using System.Net.Sockets;

namespace AttendanceServer
{
    public static class IPFilter
    {
        // Dải mạng được phép: 192.168.1.0/24
        private static readonly IPAddress AllowedNetwork =
            IPAddress.Parse("192.168.1.0");

        private static readonly int PrefixLength = 24;

        public static bool IsAllowed(IPAddress ip)
        {
            if (ip == null)
                return false;

            // Cho phép localhost (127.0.0.1)
            if (IPAddress.IsLoopback(ip))
                return true;

            // Chuyển IPv4-mapped IPv6 về IPv4
            if (ip.IsIPv4MappedToIPv6)
                ip = ip.MapToIPv4();

            // Chỉ chấp nhận IPv4
            if (ip.AddressFamily != AddressFamily.InterNetwork)
                return false;

            // Kiểm tra cấu hình PrefixLength
            if (PrefixLength < 0 || PrefixLength > 32)
                return false;

            byte[] ipBytes = ip.GetAddressBytes();
            byte[] networkBytes = AllowedNetwork.GetAddressBytes();

            int fullBytes = PrefixLength / 8;
            int remainingBits = PrefixLength % 8;

            // So sánh các byte đầy đủ
            for (int i = 0; i < fullBytes; i++)
            {
                if (ipBytes[i] != networkBytes[i])
                    return false;
            }

            // So sánh các bit còn lại
            if (remainingBits > 0)
            {
                int mask = 0xFF << (8 - remainingBits);

                if ((ipBytes[fullBytes] & mask) !=
                    (networkBytes[fullBytes] & mask))
                    return false;
            }

            return true;
        }
    }
}
