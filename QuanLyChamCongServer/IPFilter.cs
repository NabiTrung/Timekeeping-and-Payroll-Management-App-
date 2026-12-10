using System;
using System.Net;
using System.Net.Sockets;

namespace QuanLyChamCongServer
{
    public static class IPFilter
    {
        public static bool Enabled { get; set; } = false;
        public static string AllowedCidr { get; private set; } = "192.168.1.0/24";

        private static IPAddress _allowedNetwork = IPAddress.Parse("192.168.1.0");
        private static int _prefixLength = 24;

        public static bool Configure(string cidr, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(cidr))
            {
                error = "CIDR không được để trống (ví dụ: 192.168.1.0/24).";
                return false;
            }

            string[] parts = cidr.Trim().Split('/');
            if (parts.Length != 2 ||
                !IPAddress.TryParse(parts[0], out IPAddress? network) ||
                network.AddressFamily != AddressFamily.InterNetwork ||
                !int.TryParse(parts[1], out int prefix) ||
                prefix < 0 || prefix > 32)
            {
                error = "Định dạng CIDR IPv4 không hợp lệ (ví dụ: 192.168.1.0/24).";
                return false;
            }

            _allowedNetwork = network;
            _prefixLength = prefix;
            AllowedCidr = $"{network}/{prefix}";
            return true;
        }

        public static bool IsAllowed(IPAddress? ip)
        {
            if (!Enabled)
                return true;

            if (ip == null)
                return false;

            if (IPAddress.IsLoopback(ip))
                return true;

            if (ip.IsIPv4MappedToIPv6)
                ip = ip.MapToIPv4();

            if (ip.AddressFamily != AddressFamily.InterNetwork)
                return false;

            if (_prefixLength < 0 || _prefixLength > 32)
                return false;

            byte[] ipBytes = ip.GetAddressBytes();
            byte[] networkBytes = _allowedNetwork.GetAddressBytes();

            int fullBytes = _prefixLength / 8;
            int remainingBits = _prefixLength % 8;

            for (int i = 0; i < fullBytes; i++)
            {
                if (ipBytes[i] != networkBytes[i])
                    return false;
            }

            if (remainingBits > 0)
            {
                int mask = 0xFF << (8 - remainingBits);
                if ((ipBytes[fullBytes] & mask) != (networkBytes[fullBytes] & mask))
                    return false;
            }

            return true;
        }
    }
}
