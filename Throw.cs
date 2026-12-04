using HarmonyLib;
using UnityEngine;

namespace PetBucket
{
	/// <summary>
	/// Left click with the bucket: throws one unit of the selected food in front of the player.
	///
	/// The bucket's primary attack is a copy of the bombs' attack ("throw_bomb" gesture, right arm,
	/// from the same Unarmed pose). The game plays the gesture, takes the stamina and calls
	/// <see cref="Attack.OnAttackTrigger"/> at the moment of release: there, instead of the vanilla
	/// projectile, one piece of food is taken from the inventory and dropped as a normal item with
	/// some speed. Hungry creatures then eat it like any food lying on the ground.
	/// </summary>
	internal static class Throw
	{
		private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackCharacter =
			AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");
		private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackWeapon =
			AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_weapon");

		/// <summary>Gives the bucket the bombs' throw. Called while creating the bucket prefab.</summary>
		public static void Setup(ItemDrop.ItemData.SharedData shared)
		{
			GameObject? bomb = Jotunn.Managers.PrefabManager.Cache.GetPrefab<GameObject>("BombBile");
			ItemDrop? bombDrop = bomb != null ? bomb.GetComponent<ItemDrop>() : null;
			if (bombDrop == null)
			{
				Plugin.Logger.LogWarning("BombBile not found, the bucket cannot throw.");
				return;
			}
			Attack attack = bombDrop.m_itemData.m_shared.m_attack.Clone();
			// Kept as a projectile attack: the player turns towards the camera before throwing.
			attack.m_attackProjectile = null;
			attack.m_consumeItem = false; // the bucket stays, the food is taken in OnAttackTrigger
			attack.m_requiresReload = false;
			shared.m_attack = attack;
			shared.m_ammoType = ""; // no vanilla ammo: the food is handled here
			ApplyStamina(shared);

			// No secondary attack: an empty animation makes Attack.Start refuse it.
			Attack secondary = shared.m_secondaryAttack != null ? shared.m_secondaryAttack.Clone() : new Attack();
			secondary.m_attackAnimation = "";
			shared.m_secondaryAttack = secondary;
		}

		public static void ApplyStamina(ItemDrop.ItemData.SharedData? shared)
		{
			if (shared != null)
				shared.m_attack.m_attackStamina = Plugin.ThrowStamina.Value;
		}

		public static bool IsBucket(ItemDrop.ItemData? item)
			=> item?.m_dropPrefab != null && item.m_dropPrefab.name == Bucket.PrefabName;

		/// <summary>The stack of the selected food to throw from, or null after telling the player why.</summary>
		public static ItemDrop.ItemData? FindFood(Humanoid character, bool message)
		{
			if (character is not Player player)
				return null;
			string? selected = Feed.GetSelected(player);
			if (selected == null)
			{
				if (message)
					player.Message(MessageHud.MessageType.Center, "$msg_petbucket_empty");
				return null;
			}
			foreach (ItemDrop.ItemData item in player.GetInventory().GetAllItems())
				if (item.m_dropPrefab != null && item.m_dropPrefab.name == selected)
					return item;
			if (message)
			{
				GameObject? prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(selected) : null;
				string name = prefab != null ? prefab.GetComponent<ItemDrop>().m_itemData.m_shared.m_name : selected;
				player.Message(MessageHud.MessageType.Center, "$msg_outof " + name);
			}
			return null;
		}

		/// <summary>Drops one unit of food at the right hand, thrown forward and slightly up.</summary>
		public static void Release(Humanoid character)
		{
			ItemDrop.ItemData? food = FindFood(character, message: true);
			if (food == null)
				return;
			Transform t = character.transform;
			Vector3 position = t.position + Vector3.up * 1.4f + t.forward * 0.6f + t.right * 0.25f;
			// Horizontal direction of the look, raised by the configured angle.
			Vector3 forward = Vector3.ProjectOnPlane(character.GetLookDir(), Vector3.up);
			if (forward.sqrMagnitude < 0.01f)
				forward = t.forward;
			forward.Normalize();
			Vector3 direction = Quaternion.AngleAxis(-Plugin.ThrowAngle.Value, Vector3.Cross(Vector3.up, forward)) * forward;

			ItemDrop drop = ItemDrop.DropItem(food, 1, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
			character.GetInventory().RemoveItem(food, 1);
			if (drop.TryGetComponent(out Rigidbody body))
			{
				body.linearVelocity = direction * Plugin.ThrowSpeed.Value + character.GetVelocity();
				body.angularVelocity = Random.insideUnitSphere * 5f;
			}
			drop.OnPlayerDrop();
		}

		[HarmonyPatch(typeof(Attack), nameof(Attack.Start))]
		private static class StartPatch
		{
			/// <summary>No gesture and no stamina spent when there is nothing to throw.</summary>
			private static bool Prefix(Humanoid character, ItemDrop.ItemData weapon, ref bool __result)
			{
				if (!IsBucket(weapon) || FindFood(character, message: true) != null)
					return true;
				__result = false;
				return false;
			}
		}

		[HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger))]
		private static class TriggerPatch
		{
			/// <summary>Moment of release of the gesture: throw the food instead of a projectile.</summary>
			private static bool Prefix(Attack __instance)
			{
				if (!IsBucket(AttackWeapon(__instance)))
					return true;
				Humanoid character = AttackCharacter(__instance);
				if (character != null && !character.IsStaggering())
					Release(character);
				return false;
			}
		}
	}
}
