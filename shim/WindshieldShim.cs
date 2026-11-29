// WindshieldShim.cs: copy this file, unchanged, into your mod's src/ folder to use the Windshield Framework.
//
// HalfGripTools compiles each mod against the game only, so your mod cannot name the framework's classes. This file finds the
// framework while the game runs and calls it by reflection. Put "windshield" in your mod.json "requires" so the framework loads
// first, or check Windshield.Available and carry on without it.
//
// Shim for framework API version 1. https://github.com/dufsao189/HalfGripWindshieldFramework (MIT)
using System;
using System.Reflection;
using UnityEngine;

namespace WindshieldFramework.Shim
{
	/// <summary>
	/// The player car's windows. Pane ids: "windshield", "rear", "front_left", "front_right", "rear_left", "rear_right".
	/// </summary>
	internal static class Windshield
	{
		private const int ApiVersion = 1;

		private static Type api;
		private static bool looked;

		/// <summary>True when the framework is installed and speaks this shim's API version.</summary>
		public static bool Available => Api() != null;

		/// <summary>True in a race once the player's glass is split into panes.</summary>
		public static bool Ready => Available && (bool)Get("Ready");

		public static string[] Panes() => Call("Panes") as string[] ?? new string[0];

		/// <summary>Broken, or a side window wound down far enough to throw through.</summary>
		public static bool IsOpen(string pane) => Call("IsOpen", pane) is bool b && b;

		public static bool IsShattered(string pane) => Call("IsShattered", pane) is bool b && b;

		/// <summary>How far down a side window is wound, 0 to 1.</summary>
		public static float GetOpen(string pane) => Call("GetOpen", pane) is float f ? f : 0f;

		public static void SetOpen(string pane, float amount) => Call("SetOpen", pane, amount);

		/// <summary>Breaks a pane. byPlayer: the driver did it, which costs their car the framework's ShatterDamage.</summary>
		public static void Shatter(string pane, bool byPlayer) => Call("Shatter", pane, byPlayer);

		/// <summary>A world point just outside a pane and the direction out of it.</summary>
		public static bool OutsidePoint(string pane, float clearance, out Vector3 position, out Vector3 outward)
		{
			object[] args = { pane, clearance, Vector3.zero, Vector3.zero };
			bool ok = Invoke("OutsidePoint", args) is bool b && b;
			position = (Vector3)args[2];
			outward = (Vector3)args[3];
			return ok;
		}

		/// <summary>
		/// Makes a cockpit object (a game FallingObject) throwable out of the windows.
		/// routes: any of "side", "front", "toss", "mirror", comma separated; null or "" for all.
		///   side: let go of it over an open side window. front: over the broken windshield.
		///   toss: fling it up off the top of the screen, fast, out of the open rear window.
		///   mirror: let go of it gently on the rear-view mirror, out of the open rear window.
		/// minSpeed: how fast it must be moving to go out of a side window or the windshield (0 = just let go there).
		/// onThrown(paneId, worldPosition, worldVelocity): it went out. Your mod hides or destroys the object and makes whatever
		/// happens outside. Returns false if the framework is not there.
		/// </summary>
		public static bool RegisterThrowable(FallingObject item, string routes, float minSpeed, Action<string, Vector3, Vector3> onThrown)
		{
			return Available && Invoke("RegisterThrowable", new object[] { item, routes, minSpeed, onThrown }) != Missing;
		}

		public static void UnregisterThrowable(FallingObject item) => Call("UnregisterThrowable", item);

		/// <summary>onShattered(paneId, byPlayer) whenever a pane breaks.</summary>
		public static void OnShattered(Action<string, bool> onShattered) => Call("OnShattered", onShattered);

		public static void OffShattered(Action<string, bool> onShattered) => Call("OffShattered", onShattered);

		/// <summary>onOpened(paneId) when a side window is wound down far enough to throw through.</summary>
		public static void OnOpened(Action<string> onOpened) => Call("OnOpened", onOpened);

		public static void OffOpened(Action<string> onOpened) => Call("OffOpened", onOpened);

		/// <summary>onClosed(paneId) when a side window is wound back up past the point things fit through. Framework 0.2.0+.</summary>
		public static void OnClosed(Action<string> onClosed) => Call("OnClosed", onClosed);

		public static void OffClosed(Action<string> onClosed) => Call("OffClosed", onClosed);

		// --- plumbing ---

		private static readonly object Missing = new object();

		private static Type Api()
		{
			if (!looked)
			{
				looked = true;
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
				{
					Type t = a.GetType("WindshieldFramework.Api", false);
					if (t == null)
					{
						continue;
					}
					FieldInfo version = t.GetField("Version", BindingFlags.Public | BindingFlags.Static);
					int v = version != null ? (int)version.GetValue(null) : 0;
					if (v == ApiVersion)
					{
						api = t;
					}
					else
					{
						Debug.LogWarning($"WindshieldShim: the Windshield Framework speaks API version {v}, this mod's shim {ApiVersion}. Update the mod or the framework.");
					}
					break;
				}
			}
			return api;
		}

		private static object Get(string property)
		{
			PropertyInfo p = Api()?.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
			return p != null ? p.GetValue(null) : false;
		}

		private static object Call(string method, params object[] args) => Invoke(method, args) is var r && r == Missing ? null : r;

		private static object Invoke(string method, object[] args)
		{
			Type t = Api();
			if (t == null)
			{
				return Missing;
			}
			foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
			{
				if (m.Name == method && m.GetParameters().Length == args.Length)
				{
					try
					{
						return m.Invoke(null, args);
					}
					catch (TargetInvocationException e)
					{
						Debug.LogWarning($"WindshieldShim: {method} failed: {e.InnerException?.Message}");
						return Missing;
					}
				}
			}
			return Missing;
		}
	}
}
