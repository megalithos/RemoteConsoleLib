using System;
using System.Collections.Generic;
using System.Text;

namespace RemoteConsoleLib
{
    public interface IRconLogger
    {
        bool IsEnabled(LogType logLevel);
        void Log(LogType logLevel, string format);
        void Log<T1>(LogType logLevel, string format, T1 arg1);
        void Log<T1, T2>(LogType logLevel, string format, T1 arg1, T2 arg2);
        void Log<T1, T2, T3>(LogType logLevel, string format, T1 arg1, T2 arg2, T3 arg3);
        void Log<T1, T2, T3, T4>(LogType logLevel, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
        void Log<T1, T2, T3, T4, T5>(LogType logLevel, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
        void Log<T1, T2, T3, T4, T5, T6>(LogType logLevel, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6);
        void Log<T1, T2, T3, T4, T5, T6, T7>(LogType logLevel, string format, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7);
    }

    public enum LogType
    {
        Trace,
        Debug,
        Info,
        Warning,
        Error,
        Fatal
    }
}
