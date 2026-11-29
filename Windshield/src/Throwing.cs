using System;
using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// Watches one registered throwable: a cockpit object the player carries (a game <see cref="FallingObject"/>). When it gets out
	/// through an open window by one of the routes it allows, the framework works out where it leaves the car and how fast, and
	/// hands that to the owning mod, which decides what happens outside.
	///
	/// Routes:
	/// - "side": let go of it (or fling it) over an open side window.
	/// - "front": let go of it over the windshield's opening once the windshield is broken.
	/// - "toss": fling it up off the top of the screen, fast, and it goes over your shoulder and out of the open rear window.
	/// - "mirror": let go of it, gently, on the rear-view mirror, and it drops out of the open rear window you see there.
	/// Against closed glass it knocks back into the cockpit.
	/// </summary>
	internal class ThrowWatcher : MonoBehaviour
	{
		[Flags]
		public enum Route
		{
			None = 0,
			Side = 1,
			Front = 2,
			Toss = 4,
			Mirror = 8,
			All = Side | Front | Toss | Mirror
		}

		public FallingObject Item;
		public Route Routes = Route.All;
		public float MinSpeed;
		public Action<string, Vector3, Vector3> OnThrown;
		/// <summary>Closed glass knocks the item back into the cockpit. Off: the game handles it as if there were no framework (magazines).</summary>
		public bool KnockBack = true;
		/// <summary>When this says so, the item isn't watched for now (a magazine going into the gun).</summary>
		public Func<bool> Ignore;
		/// <summary>Only once the hand has let go of it, until it settles again (stuck, or taken back by the game): magazines in
		/// their rack, or flying back to it, are never thrown.</summary>
		public bool OnlyAfterRelease;

		private bool wasHeld;
		private bool flying;
		private float lastKnock;
		private static SpriteRenderer mirror;

		public static Route ParseRoutes(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return Route.All;
			}
			Route r = Route.None;
			foreach (string part in text.Split(',', ' ', '|'))
			{
				switch (part.Trim().ToLowerInvariant())
				{
					case "side": r |= Route.Side; break;
					case "front": r |= Route.Front; break;
					case "toss": r |= Route.Toss; break;
					case "mirror": r |= Route.Mirror; break;
					case "all": r |= Route.All; break;
				}
			}
			return r == Route.None ? Route.All : r;
		}

		private void LateUpdate()
		{
			if (Item == null)
			{
				Destroy(this);
				return;
			}
			bool held = Item.IsGrabbed;
			bool released = wasHeld && !held;
			wasHeld = held;
			if (released)
			{
				flying = true;
			}
			else if (held || Item.stuck || !Item.enabled)
			{
				flying = false;
			}
			if (OnlyAfterRelease && !flying)
			{
				return;
			}
			Glasshouse house = Glasshouse.Current;
			if (held || Item.stuck || house == null || house.InteriorCamera == null || (Ignore != null && Ignore()))
			{
				return;
			}
			// Viewport coordinates: the cockpit and world cameras render at different sizes.
			Vector3 screen = house.InteriorCamera.WorldToViewportPoint(Item.transform.position);
			float speed = Item.velocity.magnitude;
			Pane rear = house.Find(Pane.Rear);

			// Dropped on the rear-view mirror
			if (released && (Routes & Route.Mirror) != 0 && OnMirror(house, screen))
			{
				if (speed <= Mod.MirrorMaxSpeed.Value && rear != null && rear.IsOpen)
				{
					Throw(house, rear, speed, "dropped through the mirror");
					return;
				}
				Knock(Vector2.down * 2f, speed > Mod.MirrorMaxSpeed.Value ? "too fast for the mirror" : "rear window closed");
			}

			// Over the shoulder: off the top of the screen, going up fast
			if ((Routes & Route.Toss) != 0 && screen.y > 1f && Item.velocity.y > 0f)
			{
				if (Item.velocity.y >= Mod.TossSpeed.Value)
				{
					if (rear != null && rear.IsOpen)
					{
						Throw(house, rear, speed, "tossed over the shoulder");
						return;
					}
					Knock(new Vector2(Item.velocity.x * 0.3f, -Mathf.Abs(Item.velocity.y) * 0.3f), "hit the closed rear window");
				}
			}

			// Out of a side window, or the broken windshield
			Pane pane = house.OpeningAt(screen, (Routes & Route.Side) != 0, (Routes & Route.Front) != 0);
			if (pane != null)
			{
				if (pane.IsOpen)
				{
					if (speed >= MinSpeed)
					{
						Throw(house, pane, speed, "out of the window");
					}
				}
				else
				{
					// Closed glass: back off it, towards the middle of the screen.
					Vector2 away = pane.Side != 0 ? new Vector2(-pane.Side * Mathf.Max(2f, Mathf.Abs(Item.velocity.x) * 0.4f), Item.velocity.y) : new Vector2(Item.velocity.x, -2f);
					if (KnockBack)
					{
						Item.position += new Vector2(-pane.Side * 0.12f, pane.Side == 0 ? -0.12f : 0f);
					}
					Knock(away, pane.Id + " is closed");
				}
			}
		}

		private bool OnMirror(Glasshouse house, Vector3 screen)
		{
			if (mirror == null && house.Interior != null)
			{
				foreach (SpriteRenderer sr in house.Interior.GetComponentsInChildren<SpriteRenderer>(true))
				{
					if (sr.name == "rearviewmask_0" || (sr.sprite != null && sr.sprite.name.StartsWith("oglinda")))
					{
						mirror = sr;
						break;
					}
				}
			}
			if (mirror == null || !mirror.isVisible)
			{
				return false;
			}
			Bounds b = mirror.bounds;
			Vector3 a = house.InteriorCamera.WorldToViewportPoint(b.min);
			Vector3 c = house.InteriorCamera.WorldToViewportPoint(b.max);
			return screen.x >= Mathf.Min(a.x, c.x) && screen.x <= Mathf.Max(a.x, c.x) && screen.y >= Mathf.Min(a.y, c.y) && screen.y <= Mathf.Max(a.y, c.y);
		}

		private void Knock(Vector2 newVelocity, string why)
		{
			if (!KnockBack)
			{
				return;
			}
			Item.velocity = newVelocity;
			if (Time.unscaledTime - lastKnock > 0.3f)
			{
				lastKnock = Time.unscaledTime;
				SoundController.PlaySound2D(Sfx.Thunk, gameObject, 0.5f);
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: '{Item.name}' knocked back: {why}");
				}
			}
		}

		private void Throw(Glasshouse house, Pane pane, float speed, string how)
		{
			Vector3 outward = pane.WorldOutward;
			Vector3 at = pane.OutsidePoint(1.2f);
			Vector3 carVelocity = house.Car != null && house.Car.rb != null ? house.Car.rb.linearVelocity : Vector3.zero;
			Vector3 velocity = carVelocity + outward * (3f + Mathf.Min(speed, 30f) * 0.4f) + Vector3.up * 2f;
			if (Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: '{Item.name}' {how} ({pane.Id}{(pane.Shattered ? ", broken" : $", {pane.Open:0.00} down")}), leaving at {velocity.magnitude:0} u/s");
			}
			Action<string, Vector3, Vector3> callback = OnThrown;
			Destroy(this);
			try
			{
				callback?.Invoke(pane.Id, at, velocity);
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("Windshield: a throwable's mod failed handling its throw: " + e);
			}
		}

		private void OnDestroy()
		{
			if (mirror != null && Glasshouse.Current == null)
			{
				mirror = null;
			}
		}
	}

	/// <summary>
	/// The framework's API. Other mods cannot compile against this mod's classes (HalfGripTools compiles each mod against the
	/// game only), so they reach it by reflection through a copy of <c>WindshieldShim.cs</c>. That is why every signature here uses
	/// only game, Unity and .NET types. Pane ids: windshield, rear, front_left, front_right, rear_left, rear_right.
	/// </summary>
	public static class Api
	{
		/// <summary>Bumped when a signature below changes. The shim checks it.</summary>
		public const int Version = 1;

		private static Action<string, bool> shattered;
		private static Action<string> opened;
		private static Action<string> closed;

		/// <summary>True in a race once the player car's glass has been split into panes.</summary>
		public static bool Ready => Glasshouse.Current != null && Glasshouse.Current.Panes.Count > 0;

		/// <summary>The ids of the panes this car has.</summary>
		public static string[] Panes()
		{
			Glasshouse h = Glasshouse.Current;
			if (h == null)
			{
				return new string[0];
			}
			var ids = new string[h.Panes.Count];
			for (int i = 0; i < ids.Length; i++)
			{
				ids[i] = h.Panes[i].Id;
			}
			return ids;
		}

		/// <summary>Open enough to throw through: broken, or wound down far enough.</summary>
		public static bool IsOpen(string pane) => Get(pane)?.IsOpen ?? false;

		public static bool IsShattered(string pane) => Get(pane)?.Shattered ?? false;

		/// <summary>How far down a side window is wound, 0 to 1.</summary>
		public static float GetOpen(string pane) => Get(pane)?.Open ?? 0f;

		/// <summary>Winds a side window to <paramref name="amount"/> (0 closed, 1 down), either way. Does nothing to the windshield or rear window.</summary>
		public static void SetOpen(string pane, float amount)
		{
			Pane p = Get(pane);
			if (p != null && p.Windable && !p.Shattered)
			{
				bool was = p.IsOpen;
				p.SetOpen(amount);
				if (!was && p.IsOpen)
				{
					RaiseOpened(p.Id);
				}
				else if (was && !p.IsOpen)
				{
					RaiseClosed(p.Id);
				}
			}
		}

		/// <summary>Breaks a pane. <paramref name="byPlayer"/>: the driver did it to their own car, which costs ShatterDamage health.</summary>
		public static void Shatter(string pane, bool byPlayer)
		{
			Glasshouse.Current?.Shatter(Get(pane), byPlayer);
		}

		/// <summary>A point <paramref name="clearance"/> outside a pane, and the direction out of it, in world space.</summary>
		public static bool OutsidePoint(string pane, float clearance, out Vector3 position, out Vector3 outward)
		{
			Pane p = Get(pane);
			position = p != null ? p.OutsidePoint(clearance) : Vector3.zero;
			outward = p != null ? p.WorldOutward : Vector3.zero;
			return p != null;
		}

		/// <summary>
		/// Makes a cockpit object throwable out of the windows. <paramref name="routes"/>: any of "side", "front", "toss", "mirror"
		/// (comma separated; empty = all). <paramref name="minSpeed"/>: how fast it must be moving (cockpit units a second) to go
		/// out of a side window or the windshield; 0 = just let go of it there. <paramref name="onThrown"/> gets the pane id, the
		/// world point just outside the car and the world velocity it leaves with (the car's own plus the throw). The object itself
		/// is left alone: the mod hides or destroys it. Register again to throw it again.
		/// </summary>
		public static void RegisterThrowable(FallingObject item, string routes, float minSpeed, Action<string, Vector3, Vector3> onThrown)
		{
			if (item == null)
			{
				return;
			}
			ThrowWatcher w = item.GetComponent<ThrowWatcher>() ?? item.gameObject.AddComponent<ThrowWatcher>();
			w.Item = item;
			w.Routes = ThrowWatcher.ParseRoutes(routes);
			w.MinSpeed = Mathf.Max(0f, minSpeed);
			w.OnThrown = onThrown;
			// A mod's own registration wins over the framework's magazine watching (AmmoLoss).
			w.KnockBack = true;
			w.OnlyAfterRelease = false;
			w.Ignore = null;
		}

		public static void UnregisterThrowable(FallingObject item)
		{
			if (item != null && item.GetComponent<ThrowWatcher>() is ThrowWatcher w)
			{
				UnityEngine.Object.Destroy(w);
			}
		}

		/// <summary>Called with the pane id and whether the driver broke it, whenever a pane breaks.</summary>
		public static void OnShattered(Action<string, bool> callback) => shattered += callback;

		public static void OffShattered(Action<string, bool> callback) => shattered -= callback;

		/// <summary>Called with the pane id when a side window is wound down far enough to throw through.</summary>
		public static void OnOpened(Action<string> callback) => opened += callback;

		public static void OffOpened(Action<string> callback) => opened -= callback;

		/// <summary>Called with the pane id when a side window is wound back up past the point things fit through.</summary>
		public static void OnClosed(Action<string> callback) => closed += callback;

		public static void OffClosed(Action<string> callback) => closed -= callback;

		internal static void RaiseShattered(string pane, bool byPlayer) => Safe(() => shattered?.Invoke(pane, byPlayer));

		internal static void RaiseOpened(string pane) => Safe(() => opened?.Invoke(pane));

		internal static void RaiseClosed(string pane) => Safe(() => closed?.Invoke(pane));

		private static void Safe(Action a)
		{
			try
			{
				a();
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("Windshield: a listener failed: " + e.Message);
			}
		}

		private static Pane Get(string id) => id != null ? Glasshouse.Current?.Find(id) : null;
	}
}
