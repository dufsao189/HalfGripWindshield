using System.Collections.Generic;
using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// One pane of the player's glass: the windshield, the rear window or one of the four side windows. It is drawn by its own
	/// mesh, cut out of the car's single glass mesh, so it can be wound down or shattered on its own.
	/// </summary>
	internal class Pane
	{
		public const string Windshield = "windshield";
		public const string Rear = "rear";
		public const string FrontLeft = "front_left";
		public const string FrontRight = "front_right";
		public const string RearLeft = "rear_left";
		public const string RearRight = "rear_right";

		public readonly string Id;
		public readonly bool IsSide;
		/// <summary>-1 left, 1 right, 0 windshield or rear.</summary>
		public readonly int Side;
		/// <summary>Side windows wind down; the windshield and rear window only open by breaking.</summary>
		public bool Windable;

		public float Open;
		public bool Shattered;

		public bool IsOpen => Shattered || (Windable && Open >= Mathf.Clamp01(Mod.OpenEnough.Value));

		// Triangle corners in the glass renderer's space (as authored, closed) and in the car's space.
		private readonly Vector3[] local;
		private readonly Vector3[] car;
		private readonly Vector2[] uvs;
		private readonly Transform glass;
		private readonly Transform carTransform;

		private readonly GameObject go;
		private readonly MeshRenderer renderer;
		private readonly Mesh mesh;
		private readonly Vector3[] moved;
		private bool visible = true;

		// Car-space geometry
		public readonly Vector3 Centre;
		public readonly Vector3 Outward;
		private readonly Vector3 slideDown;
		private readonly float topY;
		// The bottom edge (the sill) as a line in the car's Z: y = sillA + sillB * z.
		private readonly float sillA, sillB;

		public Pane(string id, Transform glassTransform, Transform carTransform, Material[] materials, int layer, List<Vector3> corners, List<Vector2> cornerUvs)
		{
			Id = id;
			IsSide = id != Windshield && id != Rear;
			Side = id.EndsWith("left") ? -1 : id.EndsWith("right") ? 1 : 0;
			glass = glassTransform;
			this.carTransform = carTransform;
			local = corners.ToArray();
			uvs = cornerUvs.ToArray();
			moved = (Vector3[])local.Clone();
			car = new Vector3[local.Length];
			Vector3 sum = Vector3.zero;
			for (int i = 0; i < local.Length; i++)
			{
				car[i] = carTransform.InverseTransformPoint(glass.TransformPoint(local[i]));
				sum += car[i];
			}
			Centre = sum / Mathf.Max(1, car.Length);

			// Outward: the pane's face normal, turned away from the middle of the car.
			Vector3 n = Vector3.zero;
			for (int i = 0; i + 2 < car.Length; i += 3)
			{
				n += Vector3.Cross(car[i + 1] - car[i], car[i + 2] - car[i]);
			}
			n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
			if (Vector3.Dot(n, IsSide ? new Vector3(Side, 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(Centre.z))) < 0f)
			{
				n = -n;
			}
			Outward = n;
			// Down the glass, staying in its plane: how a wound window slides into the door.
			slideDown = Vector3.ProjectOnPlane(Vector3.down, n).normalized;

			// The sill: the line through the two lowest corners.
			int lowA = 0, lowB = -1;
			float top = float.MinValue;
			for (int i = 0; i < car.Length; i++)
			{
				top = Mathf.Max(top, car[i].y);
				if (car[i].y < car[lowA].y)
				{
					lowA = i;
				}
			}
			for (int i = 0; i < car.Length; i++)
			{
				if (Mathf.Abs(car[i].z - car[lowA].z) > 0.05f && (lowB < 0 || car[i].y < car[lowB].y))
				{
					lowB = i;
				}
			}
			topY = top;
			if (lowB >= 0)
			{
				sillB = (car[lowB].y - car[lowA].y) / (car[lowB].z - car[lowA].z);
				sillA = car[lowA].y - sillB * car[lowA].z;
			}
			else
			{
				sillB = 0f;
				sillA = car[lowA].y;
			}

			if (GlassLook.Enabled)
			{
				// The framework's own glass: its texture laid flat across the pane, edge to edge.
				uvs = PlanarUvs();
				materials = new[] { GlassLook.Material };
			}

			go = new GameObject("Pane " + id);
			go.layer = layer;
			go.transform.SetParent(glass, false);
			mesh = new Mesh { name = "Pane " + id, hideFlags = HideFlags.HideAndDontSave };
			mesh.MarkDynamic();
			mesh.vertices = moved;
			mesh.uv = uvs;
			var tris = new int[local.Length];
			for (int i = 0; i < tris.Length; i++)
			{
				tris[i] = i;
			}
			mesh.triangles = tris;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = materials;
		}

		// Each corner's place across the pane (0 to 1 each way), seen square on.
		private Vector2[] PlanarUvs()
		{
			Vector3 across = Vector3.Cross(Vector3.up, Outward);
			if (across.sqrMagnitude < 1e-4f)
			{
				across = Vector3.right;
			}
			across.Normalize();
			Vector3 upPane = Vector3.Cross(Outward, across).normalized;
			var raw = new Vector2[car.Length];
			Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
			for (int i = 0; i < car.Length; i++)
			{
				raw[i] = new Vector2(Vector3.Dot(car[i], across), Vector3.Dot(car[i], upPane));
				min = Vector2.Min(min, raw[i]);
				max = Vector2.Max(max, raw[i]);
			}
			Vector2 size = Vector2.Max(max - min, new Vector2(1e-4f, 1e-4f));
			for (int i = 0; i < raw.Length; i++)
			{
				raw[i] = new Vector2((raw[i].x - min.x) / size.x, (raw[i].y - min.y) / size.y);
			}
			return raw;
		}

		public void Destroy()
		{
			if (go != null)
			{
				Object.Destroy(go);
			}
			if (mesh != null)
			{
				Object.Destroy(mesh);
			}
		}

		/// <summary>The game shows or hides the glass as a whole (camera modes); a shattered or fully wound pane stays hidden.</summary>
		public void SetVisible(bool show)
		{
			visible = show;
			Refresh();
		}

		private void Refresh()
		{
			if (renderer != null)
			{
				renderer.enabled = visible && !Shattered && !(Windable && Open >= 0.999f);
			}
		}

		/// <summary>Winds the pane to <paramref name="amount"/> (0 closed, 1 fully down): the glass slides down its own plane into the door.</summary>
		public void SetOpen(float amount)
		{
			amount = Mathf.Clamp01(amount);
			if (Mathf.Approximately(amount, Open) && mesh.vertexCount > 0 && amount > 0f && amount < 1f)
			{
				return;
			}
			Open = amount;
			float sill = SillAt(Centre.z);
			float drop = Open * Mathf.Max(0f, topY - sill) / Mathf.Max(0.2f, -slideDown.y);
			for (int i = 0; i < car.Length; i++)
			{
				float room = (car[i].y - SillAt(car[i].z)) / Mathf.Max(0.2f, -slideDown.y);
				Vector3 c = car[i] + slideDown * Mathf.Clamp(drop, 0f, Mathf.Max(0f, room));
				moved[i] = glass.InverseTransformPoint(carTransform.TransformPoint(c));
			}
			mesh.vertices = moved;
			mesh.RecalculateBounds();
			Refresh();
		}

		private float SillAt(float z) => sillA + sillB * z;

		/// <summary>Breaks the pane for the rest of the race.</summary>
		public void Shatter()
		{
			if (Shattered)
			{
				return;
			}
			Shattered = true;
			Refresh();
			Fx.Shards(WorldCentre, carTransform.TransformDirection(Outward), Size());
		}

		private float Size()
		{
			Vector3 min = car[0], max = car[0];
			foreach (Vector3 c in car)
			{
				min = Vector3.Min(min, c);
				max = Vector3.Max(max, c);
			}
			return (max - min).magnitude;
		}

		public Vector3 WorldCentre => carTransform.TransformPoint(Centre);

		public Vector3 WorldOutward => carTransform.TransformDirection(Outward);

		/// <summary>A point just outside the pane, where a thrown thing appears.</summary>
		public Vector3 OutsidePoint(float clearance) => carTransform.TransformPoint(Centre + Outward * clearance);

		/// <summary>The middle of the pane's bottom edge, where a crank goes below it on the door.</summary>
		public Vector3 SillMiddle => new Vector3(Centre.x, SillAt(Centre.z), Centre.z);

		/// <summary>Distance along the ray to the opening (the pane as closed), or -1.</summary>
		public float HitOpening(Ray ray) => Hit(ray, local);

		/// <summary>Distance along the ray to glass still standing, or -1.</summary>
		public float HitGlass(Ray ray)
		{
			if (Shattered || (Windable && Open >= 0.999f))
			{
				return -1f;
			}
			return Hit(ray, moved);
		}

		private float Hit(Ray ray, Vector3[] corners)
		{
			float best = -1f;
			Matrix4x4 m = glass.localToWorldMatrix;
			for (int i = 0; i + 2 < corners.Length; i += 3)
			{
				if (RayTriangle(ray, m.MultiplyPoint3x4(corners[i]), m.MultiplyPoint3x4(corners[i + 1]), m.MultiplyPoint3x4(corners[i + 2]), out float d) && (best < 0f || d < best))
				{
					best = d;
				}
			}
			return best;
		}

		// Möller–Trumbore, both faces.
		private static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c, out float distance)
		{
			distance = 0f;
			Vector3 e1 = b - a, e2 = c - a;
			Vector3 p = Vector3.Cross(ray.direction, e2);
			float det = Vector3.Dot(e1, p);
			if (Mathf.Abs(det) < 1e-9f)
			{
				return false;
			}
			float inv = 1f / det;
			Vector3 t = ray.origin - a;
			float u = Vector3.Dot(t, p) * inv;
			if (u < 0f || u > 1f)
			{
				return false;
			}
			Vector3 q = Vector3.Cross(t, e1);
			float v = Vector3.Dot(ray.direction, q) * inv;
			if (v < 0f || u + v > 1f)
			{
				return false;
			}
			distance = Vector3.Dot(e2, q) * inv;
			return distance > 0f;
		}
	}
}
