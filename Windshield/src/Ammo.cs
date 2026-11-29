using System.Collections.Generic;
using UnityEngine;

namespace WindshieldFramework
{
	internal enum AmmoLossMode
	{
		/// <summary>Only in Hardcore runs.</summary>
		Hardcore,
		/// <summary>In every run.</summary>
		Always,
		/// <summary>Never: magazines stay in the car, as in the stock game.</summary>
		Off
	}

	/// <summary>
	/// Magazines (and shells, and clips: the game's <see cref="NAmmo"/>) thrown out of an open window are lost on the track, in
	/// Hardcore runs. In the stock game a magazine let go of anywhere comes back to the rack on the dash; here, one that goes
	/// out through an open window by any of the throwing routes is taken off the rack for good, and a magazine tumbles away down
	/// the road behind the car. Closed glass is left to the game, which drops the magazine and racks it again as usual.
	/// </summary>
	internal class AmmoLoss : MonoBehaviour
	{
		private Glasshouse house;
		private float lookAt;
		private readonly HashSet<NAmmo> watched = new HashSet<NAmmo>();
		private static Material magazine, brass;

		public static void Attach(Glasshouse house)
		{
			AmmoLoss a = house.GetComponent<AmmoLoss>() ?? house.gameObject.AddComponent<AmmoLoss>();
			a.house = house;
		}

		/// <summary>True when magazines out of the window are lost: by the setting, and the run's difficulty.</summary>
		public static bool Active
		{
			get
			{
				switch (Mod.AmmoLoss.Value)
				{
					case AmmoLossMode.Always: return RunState.Active;
					case AmmoLossMode.Hardcore: return RunState.Active && RunDifficulty.Hardcore;
					default: return false;
				}
			}
		}

		private void Update()
		{
			if (house == null || house.Interior == null || Time.unscaledTime < lookAt)
			{
				return;
			}
			lookAt = Time.unscaledTime + 0.25f;
			if (!Active)
			{
				return;
			}
			watched.RemoveWhere(a => a == null);
			foreach (NAmmo ammo in house.Interior.GetComponentsInChildren<NAmmo>(false))
			{
				if (watched.Contains(ammo) || ammo.GetComponent<ThrowWatcher>() != null)
				{
					continue;
				}
				watched.Add(ammo);
				NAmmo item = ammo;
				ThrowWatcher w = item.gameObject.AddComponent<ThrowWatcher>();
				w.Item = item;
				w.Routes = ThrowWatcher.Route.All;
				w.MinSpeed = 0f;
				w.KnockBack = false;
				w.OnlyAfterRelease = true;
				// Not while it's going into the gun, and not once the run isn't one that loses ammo.
				w.Ignore = () => item.busy || !Active;
				w.OnThrown = (pane, at, velocity) => Lose(item, pane, at, velocity);
			}
		}

		private void Lose(NAmmo item, string pane, Vector3 at, Vector3 velocity)
		{
			if (item == null)
			{
				return;
			}
			watched.Remove(item);
			bool spent = item.spent;
			MagazineManager rack = item.GetComponentInParent<MagazineManager>(true);
			if (rack != null)
			{
				rack.Take(item);
			}
			else
			{
				item.Release();
				Destroy(item.gameObject);
			}
			Tumble(at, velocity);
			if (Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: {(spent ? "an empty magazine" : "a magazine")} went out of the {pane} and is lost on the track{(rack != null ? $", {rack.Count} left on the rack" : "")}");
			}
		}

		// A magazine on the road: a small dark box with a brass top, bouncing and rolling to a stop, gone after a while.
		private static void Tumble(Vector3 at, Vector3 velocity)
		{
			var root = new GameObject("Lost magazine");
			root.transform.position = at;
			root.transform.rotation = Random.rotation;
			GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
			body.name = "Body";
			body.transform.SetParent(root.transform, false);
			body.transform.localScale = new Vector3(0.28f, 0.7f, 0.14f);
			body.GetComponent<MeshRenderer>().sharedMaterial = magazine ??= Make("Lost magazine", new Color32(34, 34, 38, 255));
			GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
			top.name = "Rounds";
			Object.DestroyImmediate(top.GetComponent<Collider>());
			top.transform.SetParent(root.transform, false);
			top.transform.localPosition = new Vector3(0f, 0.38f, 0f);
			top.transform.localScale = new Vector3(0.2f, 0.08f, 0.1f);
			top.GetComponent<MeshRenderer>().sharedMaterial = brass ??= Make("Lost magazine rounds", new Color32(196, 150, 62, 255));
			Rigidbody rb = root.AddComponent<Rigidbody>();
			rb.mass = 0.4f;
			rb.linearDamping = 0.05f;
			rb.angularDamping = 0.2f;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			rb.linearVelocity = velocity;
			rb.angularVelocity = Random.insideUnitSphere * 12f;
			Object.Destroy(root, 20f);
		}

		private static Material Make(string name, Color colour)
		{
			Shader s = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			var m = new Material(s) { name = name, hideFlags = HideFlags.HideAndDontSave };
			if (m.HasProperty("_BaseColor"))
			{
				m.SetColor("_BaseColor", colour);
			}
			m.color = colour;
			return m;
		}
	}
}
