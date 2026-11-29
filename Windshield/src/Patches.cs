using HarmonyLib;
using UnityEngine;

namespace WindshieldFramework
{
	// Every shot the player fires goes through Gun.FireRay, from the camera inside the car, so it passes through the car's own
	// glass first. Any pane still standing on its way breaks, and costs the car ShatterDamage: the driver did it.
	[HarmonyPatch(typeof(Gun), "FireRay")]
	internal static class PlayerShotPatch
	{
		private static void Prefix(Vector3 origin, Vector3 direction)
		{
			Glasshouse house = Glasshouse.Current;
			if (house == null || !Mod.PlayerShotsShatter.Value)
			{
				return;
			}
			try
			{
				Pane pane = house.GlassAlong(new Ray(origin, direction), 30f, out _);
				if (pane != null)
				{
					house.Shatter(pane, true);
				}
			}
			catch (System.Exception e)
			{
				Mod.Log.LogWarning("Windshield: shot check failed: " + e.Message);
			}
		}
	}

	// An enemy's bullet that meets the player's glass, about where it would hit the car, breaks that pane. It costs nothing on top
	// of the bullet's own damage.
	[HarmonyPatch(typeof(EnemyGun), "FireRay")]
	internal static class EnemyShotPatch
	{
		private static void Prefix(EnemyGun __instance, Vector3 origin, Vector3 direction)
		{
			Glasshouse house = Glasshouse.Current;
			if (house == null || !Mod.EnemyShotsShatter.Value)
			{
				return;
			}
			try
			{
				var ray = new Ray(origin, direction);
				Pane pane = house.GlassAlong(ray, 1000f, out float glassAt);
				if (pane == null)
				{
					return;
				}
				// The glass is on the car's skin: the bullet must reach about that far before anything else stops it.
				float hitAt = 1000f;
				foreach (RaycastHit hit in Physics.RaycastAll(ray, glassAt + 2f, __instance.hitLayers, QueryTriggerInteraction.Ignore))
				{
					if (hit.collider.transform.IsChildOf(__instance.transform.root) || hit.collider.GetComponentInParent<CarControllerNew>() == house.Car)
					{
						continue;
					}
					hitAt = Mathf.Min(hitAt, hit.distance);
				}
				if (glassAt <= hitAt + 0.5f)
				{
					house.Shatter(pane, false);
				}
			}
			catch (System.Exception e)
			{
				Mod.Log.LogWarning("Windshield: enemy shot check failed: " + e.Message);
			}
		}
	}

	// The game shows and hides the glass as one mesh (its camera modes). The panes follow it; the mesh itself stays hidden.
	[HarmonyPatch(typeof(CarSkinController), nameof(CarSkinController.SetWindshield))]
	internal static class SetWindshieldPatch
	{
		private static void Postfix(CarSkinController __instance, bool active)
		{
			Glasshouse house = Glasshouse.Current;
			if (house == null || __instance.windshields == null)
			{
				return;
			}
			foreach (MeshRenderer r in __instance.windshields)
			{
				if (r != null)
				{
					house.GameSetGlass(r, active);
				}
			}
		}
	}
}
