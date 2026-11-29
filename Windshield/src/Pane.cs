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

			// Outward: the pane's face normal, turned away from the middle of the car. Each triangle is turned outward before they're
			// added up: a mod's glass may be wound either way, or double sided (the Dacia's), where the two faces would cancel out.
			Vector3 hint = (IsSide ? new Vector3(Side, 0.2f, 0f) : new Vector3(0f, 0.5f, Mathf.Sign(Centre.z))).normalized;
			Vector3 n = Vector3.zero;
			for (int i = 0; i + 2 < car.Length; i += 3)
			{
				Vector3 t = Vector3.Cross(car[i + 1] - car[i], car[i + 2] - car[i]);
				n += Vector3.Dot(t, hint) < 0f ? -t : t;
			}
			n = n.sqrMagnitude > 1e-10f ? n.normalized : hint;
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

			Basis();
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

		// The pane seen square on, in the car's space: a direction across it, one up it, where its corners start (Min) and how far
		// they reach (Size) along those two, and how far out its plane is along Outward. Texture coordinates and the wipers use it.
		public Vector3 Across { get; private set; }
		public Vector3 UpPane { get; private set; }
		public Vector2 PlaneMin { get; private set; }
		public Vector2 PlaneSize { get; private set; }
		public float PlaneDepth { get; private set; }

		private void Basis()
		{
			Vector3 across = Vector3.Cross(Vector3.up, Outward);
			if (across.sqrMagnitude < 1e-4f)
			{
				across = Vector3.right;
			}
			Across = across.normalized;
			UpPane = Vector3.Cross(Outward, Across).normalized;
			Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
			float depth = 0f;
			foreach (Vector3 c in car)
			{
				var q = new Vector2(Vector3.Dot(c, Across), Vector3.Dot(c, UpPane));
				min = Vector2.Min(min, q);
				max = Vector2.Max(max, q);
				depth += Vector3.Dot(c, Outward);
			}
			PlaneMin = min;
			PlaneSize = Vector2.Max(max - min, new Vector2(1e-4f, 1e-4f));
			PlaneDepth = depth / Mathf.Max(1, car.Length);
			Curve();
		}

		// How the glass bulges out of its plane, sampled on a grid: a body's windshield can be curved by 10 cm or more (the Dacia's), and
		// the wipers ride on it.
		private const int CurveGrid = 24;
		private float[] curve;

		private void Curve()
		{
			int g = CurveGrid;
			curve = new float[g * g];
			var filled = new bool[g * g];
			for (int i = 0; i < curve.Length; i++)
			{
				curve[i] = float.MinValue;
			}
			// The corners in plane coordinates (metres from the bottom left) and depth (along Outward, from the plane).
			var q = new Vector3[car.Length];
			for (int i = 0; i < car.Length; i++)
			{
				q[i] = new Vector3(Vector3.Dot(car[i], Across) - PlaneMin.x, Vector3.Dot(car[i], UpPane) - PlaneMin.y, Vector3.Dot(car[i], Outward) - PlaneDepth);
			}
			for (int cy = 0; cy < g; cy++)
			{
				for (int cx = 0; cx < g; cx++)
				{
					var p = new Vector2((cx + 0.5f) / g * PlaneSize.x, (cy + 0.5f) / g * PlaneSize.y);
					for (int i = 0; i + 2 < q.Length; i += 3)
					{
						if (Barycentric(p, q[i], q[i + 1], q[i + 2], out float u, out float v, out float w))
						{
							float d = q[i].z * u + q[i + 1].z * v + q[i + 2].z * w;
							int k = cy * g + cx;
							if (d > curve[k])
							{
								curve[k] = d;
								filled[k] = true;
							}
						}
					}
				}
			}
			// Cells off the glass (its rounded corners, below the sill) take the depth of the nearest cell on it.
			var copy = (float[])curve.Clone();
			for (int k = 0; k < curve.Length; k++)
			{
				if (filled[k])
				{
					continue;
				}
				int best = -1, bestD = int.MaxValue;
				for (int j = 0; j < curve.Length; j++)
				{
					if (filled[j])
					{
						int dx = j % g - k % g, dy = j / g - k / g, d = dx * dx + dy * dy;
						if (d < bestD)
						{
							bestD = d;
							best = j;
						}
					}
				}
				copy[k] = best >= 0 ? curve[best] : 0f;
			}
			curve = copy;
		}

		private static bool Barycentric(Vector2 p, Vector3 a, Vector3 b, Vector3 c, out float u, out float v, out float w)
		{
			float det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
			u = v = w = 0f;
			if (Mathf.Abs(det) < 1e-9f)
			{
				return false;
			}
			u = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / det;
			v = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / det;
			w = 1f - u - v;
			const float e = -1e-4f;
			return u >= e && v >= e && w >= e;
		}

		/// <summary>How far the glass surface stands out of the pane's plane (along Outward) at a point, in metres across and up from its bottom left corner.</summary>
		public float DepthAt(Vector2 metres)
		{
			if (curve == null)
			{
				return 0f;
			}
			int g = CurveGrid;
			float fx = Mathf.Clamp(metres.x / PlaneSize.x * g - 0.5f, 0f, g - 1.001f);
			float fy = Mathf.Clamp(metres.y / PlaneSize.y * g - 0.5f, 0f, g - 1.001f);
			int x = (int)fx, y = (int)fy;
			float tx = fx - x, ty = fy - y;
			float a = Mathf.Lerp(curve[y * g + x], curve[y * g + x + 1], tx);
			float b = Mathf.Lerp(curve[(y + 1) * g + x], curve[(y + 1) * g + x + 1], tx);
			return Mathf.Lerp(a, b, ty);
		}

		/// <summary>A point on the pane's plane, in the car's space, from metres across and up from its bottom left corner.</summary>
		public Vector3 PlanePoint(Vector2 metres, float outward = 0f)
		{
			return Across * (PlaneMin.x + metres.x) + UpPane * (PlaneMin.y + metres.y) + Outward * (PlaneDepth + outward);
		}

		// Each corner's place across the pane (0 to 1 each way), seen square on.
		private Vector2[] PlanarUvs()
		{
			var raw = new Vector2[car.Length];
			for (int i = 0; i < car.Length; i++)
			{
				raw[i] = new Vector2((Vector3.Dot(car[i], Across) - PlaneMin.x) / PlaneSize.x, (Vector3.Dot(car[i], UpPane) - PlaneMin.y) / PlaneSize.y);
			}
			return raw;
		}

		/// <summary>Draws the pane with its own material instead of the shared glass (the windshield's live one).</summary>
		public void SetMaterial(Material m)
		{
			if (renderer != null && m != null)
			{
				renderer.sharedMaterial = m;
			}
			if (stripRenderer != null && m != null)
			{
				stripRenderer.sharedMaterial = m;
			}
		}

		// The headliner strip: the glass carried on up past its top edge, seen only from the cockpit. The cockpit is the game's stock
		// interior whatever the body, and its windshield opening can reach higher than a mod body's glass (the Dacia's): without the
		// strip there's a band of no glass along the top of the view. The interior hides wherever the strip overshoots; from
		// outside it would poke through the roof, so it's hidden there.
		private GameObject strip;
		private Mesh stripMesh;
		private MeshRenderer stripRenderer;
		private bool cockpit;

		public void AddHeadlinerStrip(float metres)
		{
			// Across the top edge of the glass: the corners within 5 cm of it.
			float xa = float.MaxValue, xb = float.MinValue;
			foreach (Vector3 c in car)
			{
				float u = Vector3.Dot(c, UpPane) - PlaneMin.y;
				if (u >= PlaneSize.y - 0.05f)
				{
					float x = Vector3.Dot(c, Across) - PlaneMin.x;
					xa = Mathf.Min(xa, x);
					xb = Mathf.Max(xb, x);
				}
			}
			if (xb - xa < 0.1f)
			{
				return;
			}
			const int cols = 12, rows = 3;
			var v = new Vector3[(cols + 1) * (rows + 1)];
			var uv = new Vector2[v.Length];
			for (int r = 0; r <= rows; r++)
			{
				// From just below the top edge, so there's no seam, up past it.
				float up = PlaneSize.y - 0.01f + (metres + 0.01f) * r / rows;
				for (int k = 0; k <= cols; k++)
				{
					float x = Mathf.Lerp(xa, xb, k / (float)cols);
					var p = PlanePoint(new Vector2(x, up), DepthAt(new Vector2(x, PlaneSize.y - 0.02f)));
					v[r * (cols + 1) + k] = glass.InverseTransformPoint(carTransform.TransformPoint(p));
					// The texture mirrored about the top edge, so the strip carries on the glass's own picture without a seam.
					uv[r * (cols + 1) + k] = new Vector2(x / PlaneSize.x, Mathf.Max(0f, 2f - up / PlaneSize.y));
				}
			}
			var tris = new int[cols * rows * 6];
			int i = 0;
			for (int r = 0; r < rows; r++)
			{
				for (int k = 0; k < cols; k++)
				{
					int a = r * (cols + 1) + k, b = a + 1, c = a + cols + 1, d = c + 1;
					tris[i++] = a; tris[i++] = c; tris[i++] = b;
					tris[i++] = b; tris[i++] = c; tris[i++] = d;
				}
			}
			stripMesh = new Mesh { name = "Pane " + Id + " headliner strip", hideFlags = HideFlags.HideAndDontSave, vertices = v, uv = uv, triangles = tris };
			stripMesh.RecalculateNormals();
			stripMesh.RecalculateBounds();
			strip = new GameObject("Pane " + Id + " headliner strip") { layer = go.layer };
			strip.transform.SetParent(glass, false);
			strip.AddComponent<MeshFilter>().sharedMesh = stripMesh;
			stripRenderer = strip.AddComponent<MeshRenderer>();
			stripRenderer.sharedMaterial = renderer.sharedMaterial;
			stripRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			Refresh();
		}

		/// <summary>The view is the cockpit's (the game hides its own glass there).</summary>
		public void SetCockpit(bool inCockpit)
		{
			cockpit = inCockpit;
			Refresh();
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
			if (strip != null)
			{
				Object.Destroy(strip);
			}
			if (stripMesh != null)
			{
				Object.Destroy(stripMesh);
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
			if (stripRenderer != null)
			{
				stripRenderer.enabled = visible && cockpit && !Shattered;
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
