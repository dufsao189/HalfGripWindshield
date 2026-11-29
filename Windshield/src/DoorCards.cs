using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// Where the game's door cards have their window winder: a lever printed in a round recess, below the window. Baked from the
	/// game's files (the interior texture and the door mesh, which can't be read at runtime) by tools/bake_doors.py. All in the
	/// car body's space (CarBodyPivot).
	/// </summary>
	internal static class DoorCards
	{
		internal sealed class Door
		{
			/// <summary>-1 left (driver), 1 right.</summary>
			public readonly int Side;
			/// <summary>The middle of the round recess, where the crank turns.</summary>
			public readonly Vector3 Boss;
			/// <summary>The end of the printed lever: the crank's arm reaches here.</summary>
			public readonly Vector3 Tip;
			/// <summary>Out of the door card, into the cabin.</summary>
			public readonly Vector3 Inward;
			/// <summary>A patch of plain door card over the printed lever: corners and their texture coordinates.</summary>
			public readonly Vector3[] Patch;
			public readonly Vector2[] PatchUvs;

			public Door(int side, Vector3 boss, Vector3 tip, Vector3 inward, Vector3[] patch, Vector2[] patchUvs)
			{
				Side = side;
				Boss = boss;
				Tip = tip;
				Inward = inward;
				Patch = patch;
				PatchUvs = patchUvs;
			}
		}

		private sealed class Interior
		{
			public string Mesh;
			public int VertexCount;
			public Door[] Doors;
		}

		private static readonly Interior[] All =
		{
			// InteriorCar1: the stock body
			new Interior
			{
				Mesh = "Cube.009", VertexCount = 384, Doors = new[]
				{
					new Door(-1, new Vector3(-1.2835f, 1.3234f, 0.3208f), new Vector3(-1.2835f, 1.3264f, 0.0416f), new Vector3(1.0000f, 0.0000f, 0.0000f), new[] { new Vector3(-1.2835f, 1.4341f, -0.0817f), new Vector3(-1.2835f, 1.2181f, -0.0819f), new Vector3(-1.2835f, 1.2124f, 0.4388f), new Vector3(-1.2835f, 1.4285f, 0.4389f) }, new[] { new Vector2(0.0533f, 0.6364f), new Vector2(0.0776f, 0.6364f), new Vector2(0.0776f, 0.5776f), new Vector2(0.0533f, 0.5776f) }),
					new Door(1, new Vector3(1.3259f, 1.3234f, 0.3208f), new Vector3(1.3259f, 1.3264f, 0.0416f), new Vector3(-1.0000f, 0.0000f, 0.0000f), new[] { new Vector3(1.3259f, 1.4341f, -0.0817f), new Vector3(1.3259f, 1.2181f, -0.0819f), new Vector3(1.3259f, 1.2124f, 0.4388f), new Vector3(1.3259f, 1.4285f, 0.4389f) }, new[] { new Vector2(0.0533f, 0.6364f), new Vector2(0.0776f, 0.6364f), new Vector2(0.0776f, 0.5776f), new Vector2(0.0533f, 0.5776f) }),
				}
			},
			// InteriorCar2: Scrap Body, Eagle Wing, Aero Tough
			new Interior
			{
				Mesh = "Cube.009", VertexCount = 290, Doors = new[]
				{
					new Door(-1, new Vector3(-1.2593f, 1.3245f, 0.4455f), new Vector3(-1.2593f, 1.3273f, 0.1848f), new Vector3(1.0000f, 0.0000f, 0.0000f), new[] { new Vector3(-1.2593f, 1.4249f, 0.0696f), new Vector3(-1.2593f, 1.2292f, 0.0694f), new Vector3(-1.2593f, 1.2241f, 0.5557f), new Vector3(-1.2593f, 1.4198f, 0.5558f) }, new[] { new Vector2(0.0533f, 0.6364f), new Vector2(0.0776f, 0.6364f), new Vector2(0.0776f, 0.5776f), new Vector2(0.0533f, 0.5776f) }),
					new Door(1, new Vector3(1.2762f, 1.3245f, 0.4455f), new Vector3(1.2762f, 1.3273f, 0.1848f), new Vector3(-1.0000f, 0.0000f, 0.0000f), new[] { new Vector3(1.2762f, 1.4249f, 0.0696f), new Vector3(1.2762f, 1.2292f, 0.0694f), new Vector3(1.2762f, 1.2241f, 0.5557f), new Vector3(1.2762f, 1.4198f, 0.5558f) }, new[] { new Vector2(0.0533f, 0.6364f), new Vector2(0.0776f, 0.6364f), new Vector2(0.0776f, 0.5776f), new Vector2(0.0533f, 0.5776f) }),
				}
			},
		};

		/// <summary>The door card of the interior showing in this car, its body's transform, and its door on one side; or false.</summary>
		public static bool Find(Transform car, int side, out Door door, out MeshRenderer card, out Transform body)
		{
			door = null;
			card = null;
			body = null;
			foreach (MeshRenderer r in car.GetComponentsInChildren<MeshRenderer>(false))
			{
				MeshFilter f = r.GetComponent<MeshFilter>();
				if (f == null || f.sharedMesh == null)
				{
					continue;
				}
				foreach (Interior i in All)
				{
					if (f.sharedMesh.name != i.Mesh || f.sharedMesh.vertexCount != i.VertexCount)
					{
						continue;
					}
					foreach (Door d in i.Doors)
					{
						if (d.Side == side)
						{
							door = d;
							card = r;
							body = BodyOf(r.transform, car);
							return true;
						}
					}
				}
			}
			return false;
		}

		/// <summary>The transform the baked points are in: CarBodyPivot, which moves with the body on its springs.</summary>
		public static Transform BodyOf(Transform t, Transform car)
		{
			for (Transform p = t; p != null; p = p.parent)
			{
				if (p.name == "CarBodyPivot")
				{
					return p;
				}
				if (p == car)
				{
					break;
				}
			}
			return car;
		}
	}
}
