using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RemoteConsoleLib
{
    public readonly struct ConnectionId : IEquatable<ConnectionId>
    {
        public ulong Value { get; }

        public ConnectionId(ulong value) => Value = value;

        public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

        public bool Equals(ConnectionId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is ConnectionId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();

        public static bool operator ==(ConnectionId left, ConnectionId right) => left.Equals(right);
        public static bool operator !=(ConnectionId left, ConnectionId right) => !left.Equals(right);

        public static implicit operator ConnectionId(ulong value) => new ConnectionId(value);
        public static implicit operator ulong(ConnectionId id) => id.Value;
    }
}
