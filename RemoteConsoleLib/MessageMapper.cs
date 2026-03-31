using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace RemoteConsoleLib
{
    public static class MessageIdTypeMapper
    {
        private static bool _initialized = false;
        private static Dictionary<MessageId, Type> _idToType = null!;
        private static Dictionary<Type, MessageId> _typeToId = null!;

        public static MessageId GetMessageId(Type type)
        {
            EnsureInit();
            if (_typeToId.TryGetValue(type, out var id)) return id;
            throw new KeyNotFoundException($"MessageId not found for type '{type.FullName}'.");
        }

        public static Type GetType(MessageId id)
        {
            EnsureInit();
            if (_idToType.TryGetValue(id, out var t)) return t;
            throw new KeyNotFoundException($"Type not found for MessageId '{id}'.");
        }

        private static void EnsureInit()
        {
            if (_initialized) return;

            var idToType = new Dictionary<MessageId, Type>();
            var typeToId = new Dictionary<Type, MessageId>();

            var asm = typeof(Message).Assembly;
            foreach (var t in asm.GetTypes())
            {
                if (t.IsAbstract) continue;
                if (!typeof(Message).IsAssignableFrom(t)) continue;

                var attr = t.GetCustomAttribute<MessageIdAttribute>(inherit: false);
                if (attr is null) continue;

                var id = attr.messageId;

                if (idToType.ContainsKey(id))
                    throw new InvalidOperationException($"Duplicate mapping for MessageId '{id}': '{idToType[id].FullName}' and '{t.FullName}'.");

                if (typeToId.ContainsKey(t))
                    throw new InvalidOperationException($"Type '{t.FullName}' already mapped to MessageId '{typeToId[t]}'.");

                idToType[id] = t;
                typeToId[t] = id;
            }

            _idToType = idToType;
            _typeToId = typeToId;
            _initialized = true;
        }
    }
}