using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetBucket
{
	/// <summary>
	/// The feed bucket: a clone of the Dvergr lantern whose visuals are replaced by the mesh of the
	/// "bucket" building piece. Held in the left hand alone (TwoHandedWeaponLeft), arms hanging (Unarmed).
	///
	/// The lantern swings on its own through Unity physics, no script involved:
	///   attach      kinematic Rigidbody, follows the hand
	///   └ equiped   dynamic Rigidbody + ConfigurableJoint to attach (rotations free, anchor z=0.33)
	///     └ default mesh
	/// We keep that pendulum and only swap the meshes and drop the light, flames and sound.
	/// Inside "equiped", +z points up (attach is rotated -90° around x) and the hinge is at z≈0.33.
	/// </summary>
	internal static class Bucket
	{
		public const string PrefabName = "PetBucket";
		private const string BasePrefab = "Lantern";
		private const string MeshPrefab = "bucket";
		private const float HingeZ = 0.4f;
		/// <summary>Rotation of the lantern mesh under "equiped" (+90° around x): mesh up = equiped +z.</summary>
		private static readonly Quaternion HandUpright = Quaternion.Euler(90f, 0f, 0f);

		private static GameObject? _prefab;
		private static ItemDrop.ItemData.SharedData? _shared;
		internal static Bounds MeshBounds => _bounds;
		private static Bounds _bounds;

		public static void Create()
		{
			PrefabManager.OnVanillaPrefabsAvailable -= Create;

			GameObject? source = PrefabManager.Cache.GetPrefab<GameObject>(MeshPrefab);
			MeshFilter? sourceFilter = source != null ? source.GetComponentInChildren<MeshFilter>(true) : null;
			MeshRenderer? sourceRenderer = source != null ? source.GetComponentInChildren<MeshRenderer>(true) : null;
			if (source == null || sourceFilter == null || sourceFilter.sharedMesh == null || sourceRenderer == null)
			{
				Plugin.Logger.LogError($"Prefab '{MeshPrefab}' or its mesh not found, the bucket is not created.");
				return;
			}
			Mesh mesh = sourceFilter.sharedMesh;
			Material[] materials = sourceRenderer.sharedMaterials;
			_bounds = mesh.bounds;

			var config = new ItemConfig
			{
				Name = "$item_petbucket",
				Description = "$item_petbucket_description",
				CraftingStation = CraftingStations.Workbench,
				Weight = 1f,
				Requirements = new[]
				{
					new RequirementConfig("Wood", 4, 0, true),
					new RequirementConfig("LeatherScraps", 2, 0, true),
				},
			};
			Sprite? icon = RenderManager.Instance.Render(source, RenderManager.IsometricRotation);
			if (icon != null)
				config.Icons = new[] { icon };

			var item = new CustomItem(PrefabName, BasePrefab, config);
			_prefab = item.ItemPrefab;

			StripLantern(_prefab, mesh, materials);
			ApplyLayout();
			Transform? handAttach = _prefab.transform.Find("attach");
			if (handAttach != null)
				handAttach.gameObject.AddComponent<BucketContents>();

			ItemDrop.ItemData.SharedData shared = item.ItemDrop.m_itemData.m_shared;
			// Left hand only, like a bow: equipping it puts away whatever is held, and any weapon,
			// tool, torch or shield taken afterwards replaces it. No patch needed.
			shared.m_itemType = ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft;
			// Arm pose from the config (Unarmed by default: arms hanging, as in the start screen).
			// Only the Torch type gets the forced "LeftTorch" pose in the left hand.
			_shared = shared;
			ApplyPose();
			shared.m_movementModifier = 0f;
			shared.m_useDurability = false;
			shared.m_armor = 0f;
			shared.m_armorPerLevel = 0f;
			// Left click: throw one piece of the selected food, with the bombs' gesture.
			Throw.Setup(shared);

			ItemManager.Instance.AddItem(item);
			Plugin.Logger.LogInfo("Feed bucket registered.");
		}

		/// <summary>Replaces the three lantern meshes (ground, belt, hand) and removes lights, flames and sound.</summary>
		private static void StripLantern(GameObject prefab, Mesh mesh, Material[] materials)
		{
			// The root carries a particle system (glow of the lantern lying on the ground).
			foreach (ParticleSystem ps in prefab.GetComponents<ParticleSystem>())
			{
				ParticleSystem.EmissionModule emission = ps.emission;
				emission.enabled = false;
			}
			foreach (ParticleSystemRenderer r in prefab.GetComponents<ParticleSystemRenderer>())
				r.enabled = false;

			foreach (string path in new[] { "default", "attach_back/default", "attach/equiped/default" })
			{
				Transform? t = prefab.transform.Find(path);
				if (t == null)
				{
					Plugin.Logger.LogWarning($"Lantern child '{path}' not found.");
					continue;
				}
				DestroyChildren(t, keep: null);
				t.GetComponent<MeshFilter>().sharedMesh = mesh;
				t.GetComponent<MeshRenderer>().sharedMaterials = materials;
			}

			Transform? equiped = prefab.transform.Find("attach/equiped");
			if (equiped != null)
				DestroyChildren(equiped, keep: "default");
		}

		private static void DestroyChildren(Transform parent, string? keep)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				Transform child = parent.GetChild(i);
				if (child.name != keep)
					Object.DestroyImmediate(child.gameObject);
			}
		}

		public static void ApplyStamina() => Throw.ApplyStamina(_shared);

		/// <summary>
		/// Arm pose of the bucket. Items in the inventory share the prefab's shared data, so the
		/// change applies to every bucket on the next equip.
		/// </summary>
		public static void ApplyPose()
		{
			if (_shared != null)
				_shared.m_animationState = Plugin.Pose.Value;
		}

		/// <summary>Size and position of the meshes, from the config. Takes effect on the next equip.</summary>
		public static void ApplyLayout()
		{
			if (_prefab == null)
				return;
			float s = Plugin.BucketScale.Value;
			Vector3 scale = Vector3.one * s;

			// On the ground: bottom of the bucket on the ground.
			Transform? ground = _prefab.transform.Find("default");
			if (ground != null)
			{
				ground.localScale = scale;
				ground.localPosition = new Vector3(0f, -_bounds.min.y * s, 0f);
				if (ground.TryGetComponent(out BoxCollider box))
				{
					box.center = _bounds.center;
					box.size = _bounds.size;
				}
			}

			// Put away ("attach_back"): at the belt, m_attachOverride = Tool sends it to BackTool_attach under the hips.
			Transform? back = _prefab.transform.Find("attach_back/default");
			if (back != null)
				back.localScale = scale;

			// In hand: the rim hangs HandleLength below the hinge.
			Transform? hand = _prefab.transform.Find("attach/equiped/default");
			if (hand != null)
			{
				hand.localScale = scale;
				float pivotZ = HingeZ - Plugin.HandleLength.Value - _bounds.max.y * s;
				hand.localPosition = new Vector3(0f, 0f, pivotZ);
				// The lantern's rotation makes the mesh upright; then turn it around its own
				// vertical axis (mesh y) so that the handle lies in the hand.
				hand.localRotation = HandUpright * Quaternion.Euler(0f, Plugin.HandleRotation.Value, 0f);
			}
		}
	}
}
