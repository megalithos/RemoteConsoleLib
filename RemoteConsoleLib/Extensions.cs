using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace RemoteConsoleLib
{
    internal static class Extensions
    {
        public static string ToStringBasedOnIPFormat(this IPEndPoint endPoint)
        {
            if (endPoint.Address.IsIPv4MappedToIPv6)
                return $"{endPoint.Address.MapToIPv4()}:{endPoint.Port}";

            return endPoint.ToString();
        }
    }
}
