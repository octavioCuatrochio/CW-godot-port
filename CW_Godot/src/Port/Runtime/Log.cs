using System;
using System.Diagnostics;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// The game's log (phase 5.5): Unity's Debug.Log* semantics on Godot's output. Every message goes to the log callbacks the
	/// game registers (RegisterCallback: the in-game console, error reports) with the call-site stack trace, then
	/// to Godot (errors/exceptions PushError, warnings PushWarning, the rest Print). src/Lib calls it directly (phase 5.10-5.12).
	public static class Log
	{
		public delegate void Callback(string condition, string stackTrace, LogType type);
		static event Callback s_Received;
		/// Unity Application.RegisterLogCallback: every later Debug.Log*/exception message reaches the handler.
		public static void RegisterCallback(Callback handler) { s_Received += handler; }
		internal static void UnregisterCallback(Callback handler) { s_Received -= handler; }
		public static void Info(object message) => Write(message?.ToString() ?? "Null", LogType.Log, null);
		public static void Warning(object message) => Write(message?.ToString() ?? "Null", LogType.Warning, null);
		public static void Error(object message) => Write(message?.ToString() ?? "Null", LogType.Error, null);
		/// Debug.Log*(message, context): the context object only selects the editor's console entry; ignored (src/Lib passes one)
		public static void Info(object message, Object context) => Write(message?.ToString() ?? "Null", LogType.Log, null);
		public static void Warning(object message, Object context) => Write(message?.ToString() ?? "Null", LogType.Warning, null);
		public static void Error(object message, Object context) => Write(message?.ToString() ?? "Null", LogType.Error, null);
		public static void Exception(Exception exception) => Write(exception?.ToString() ?? "Null", LogType.Exception, exception);

		internal static void Write(string condition, LogType type, Exception exception)
		{
			// Unity captures the stack at the call site: skip this method and the public wrapper
			var stackTrace = exception != null ? exception.StackTrace : new StackTrace(2, true).ToString();
			s_Received?.Invoke(condition, stackTrace ?? "", type);
			switch (type)
			{
				case LogType.Error:
				case LogType.Exception: Godot.GD.PushError(condition); break;
				case LogType.Warning: Godot.GD.PushWarning(condition); break;
				default: Godot.GD.Print(condition); break;
			}
		}
	}
}
