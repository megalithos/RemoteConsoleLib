using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace RemoteConsoleLib
{
    internal static class AddressUtil
    {
        public static (IPAddress, ushort) ValidateAndGetAddress(string ipAddress, string port)
        {
            if (!IPAddress.TryParse(ipAddress, out IPAddress address))
                throw new ArgumentException($"bad format for {nameof(ipAddress)}");

            if (!ushort.TryParse(port, out ushort portValue))
                throw new ArgumentException($"bad format for {nameof(port)}");

            return (address, portValue);
        }
    }
}
