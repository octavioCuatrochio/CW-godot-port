using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// MonoBehaviour.Invoke/InvokeRepeating/CancelInvoke/IsInvoking (phase 5.9), unchanged Unity semantics on UnityRuntime's
	/// invoke list: the method is found by name on the runtime type (some names are data, e.g. PopupGUI close methods),
	/// runs in the slot after Update on Godot timers, repeats are scheduled from the previous target time.
	public static class Invokes
	{
		public static void Invoke(MonoBehaviour mb, string method, float time) => UnityRuntime.Invoke(mb, method, time, -1f);
		public static void InvokeRepeating(MonoBehaviour mb, string method, float time, float repeatRate) => UnityRuntime.Invoke(mb, method, time, repeatRate);
		public static void CancelInvoke(MonoBehaviour mb) => UnityRuntime.CancelInvoke(mb, null);
		public static void CancelInvoke(MonoBehaviour mb, string method) => UnityRuntime.CancelInvoke(mb, method);
		public static bool IsInvoking(MonoBehaviour mb) => UnityRuntime.IsInvoking(mb, null);
		public static bool IsInvoking(MonoBehaviour mb, string method) => UnityRuntime.IsInvoking(mb, method);
	}
}
