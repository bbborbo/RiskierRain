using EntityStates;
using EntityStates.FalseSon;
using RoR2;
using RoR2.Projectile;
using SurvivorTweaks.SurvivorTweaks;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace SurvivorTweaks.States.FalseSon
{
    public class LunarSpikesDuplex : BaseSkillState
	{
		public GameObject projectilePrefab => Addressables.LoadAssetAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.LunarSpike_prefab).WaitForCompletion();
		public GameObject muzzleflashEffectPrefab => Addressables.LoadAssetAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.MuzzleflashFalseSonFire_prefab).WaitForCompletion();
		public float procCoefficient => FalseSonTweaks.spikeDuplexProcCoefficient;
		public float damageCoefficient => FalseSonTweaks.spikeDuplexDamageCoefficient;
		public float force = 20f;

		public static float attackSpeedAltAnimationThreshold => LunarSpikesShotgun.attackSpeedAltAnimationThreshold;
		public float baseDuration = 0.25f;

		public static float bloom => LunarSpikesShotgun.bloom;

		private float duration;

		private bool hasFiredSpike;
		private bool hasFiredSpikeAgain;

		private string muzzleString = "MuzzleRight";
		public string primaryForcedExitAnimationName = "SwingClubRightSpikeEnding";

		private Transform muzzleTransform;

		private Animator animator;

		private ChildLocator childLocator;
		private BuffIndex skillsDisabledBuffIndex;

		public override void OnEnter()
		{
			base.OnEnter();
			this.InitializeLunarSpike();
            if (this.isAuthority)
			{
				this.FireLunarSpike(ref hasFiredSpike, Mathf.CeilToInt((float)activatorSkillSlot.maxStock / 2f));
			}
			EffectManager.SimpleMuzzleFlash(this.muzzleflashEffectPrefab, base.gameObject, this.muzzleString, false);
			this.skillsDisabledBuffIndex = DLC2Content.Buffs.DisableAllSkills.buffIndex;
		}
		protected void InitializeLunarSpike()
		{
			this.duration = this.baseDuration / this.attackSpeedStat;
			base.characterBody.SetAimTimer(this.duration);
			this.childLocator = base.GetModelChildLocator();
			this.muzzleTransform = this.childLocator.FindChild(this.muzzleString);
			FalseSonController falseSonController;
			if (base.TryGetComponent<FalseSonController>(out falseSonController))
			{
				falseSonController.resetClubStep = true;
			}
			Animator modelAnimator = base.GetModelAnimator();
			modelAnimator.SetBool("swingClubRightForcedEndSpikes", true);
			modelAnimator.SetBool("forceExitLaserBurst", true);
			if (this.attackSpeedStat < LunarSpikes.attackSpeedAltAnimationThreshold)
			{
				base.PlayCrossfade("Gesture, RightArm, Override", "FireLunarSpike", "LunarSpike.playbackRate", this.duration, 0.1f);
			}
			else
			{
				base.PlayAnimation("Gesture, RightArm, Override", "HoldGauntletsUp", "LunarSpike.playbackRate", this.duration, 0f);
			}
			if (modelAnimator.GetFloat("SwingClubSpecialExit.active") <= 0f)
			{
				if (modelAnimator.GetFloat("SwingClub.durationActive") > 0f || modelAnimator.GetFloat("SwingClubExit.durationActive") > 0.5f)
				{
					base.PlayCrossfade("Gesture, Override", this.primaryForcedExitAnimationName, 0.1f);
					base.PlayCrossfade("FullBody, Override", "BufferEmpty", 0.1f);
					return;
				}
				if (modelAnimator.GetFloat("SwingClubExit.durationActive") > 0.5f)
				{
					base.PlayCrossfade("Gesture, Override", this.primaryForcedExitAnimationName, 0.05f);
					base.PlayCrossfade("FullBody, Override", "BufferEmpty", 0.05f);
				}
			}
		}

		public override void OnExit()
		{
			base.OnExit();
		}

		private void FireLunarSpike(ref bool hasSpiked, int spikeCount, bool flip = false)
		{
			if (hasSpiked)
			{
				return;
			}
			base.characterBody.AddSpreadBloom(LunarSpikesShotgun.bloom);
			hasSpiked = true;

			spikeCount = Mathf.Min(spikeCount, activatorSkillSlot.stock);
			activatorSkillSlot.DeductStock(spikeCount);

			InputBankTest.AimRayInfo cameraAimRay = base.GetCameraAimRay(this.muzzleString);
			ref Ray ptr = ref cameraAimRay.ray;
			TrajectoryAimAssist.ApplyTrajectoryAimAssist(ref ptr, this.projectilePrefab, base.gameObject, 1f);
			if (this.childLocator)
			{
				this.muzzleTransform = this.childLocator.FindChild(this.muzzleString);
			}
			if (this.muzzleflashEffectPrefab)
			{
				EffectManager.SimpleMuzzleFlash(this.muzzleflashEffectPrefab, base.gameObject, this.muzzleString, false);
			}
			if (base.isAuthority)
			{
				for (int i = 0; i < spikeCount; i++)
				{
					switch (i % 9)
					{
						case 0:
							FireProjectile(ref ptr, 0, 0);
							break;
						case 1:
							FireProjectile(ref ptr, -3,0);
							break;
						case 2:
							FireProjectile(ref ptr, 3, 0);
							break;
						case 3:
							FireProjectile(ref ptr, 0, -3);
							break;
						case 4:
							FireProjectile(ref ptr, 0,3);
							break;
						case 5:
							FireProjectile(ref ptr, 6,6);
							break;
						case 6:
							FireProjectile(ref ptr, 6,-6);
							break;
						case 7:
							FireProjectile(ref ptr, 6,6);
							break;
						case 8:
							FireProjectile(ref ptr, -6,6);
							break;
					}
				}
			}
			void FireProjectile(ref Ray ptr, float yawBonus, float pitchBonus)
			{
                if (flip)
                {
					pitchBonus = yawBonus + pitchBonus;
					yawBonus = pitchBonus - yawBonus;
					pitchBonus -= yawBonus;
                }
				FireProjectileInfo fireProjectileInfo = new FireProjectileInfo
				{
					projectilePrefab = this.projectilePrefab,
					position = ptr.origin,
					rotation = Util.QuaternionSafeLookRotation(Util.ApplySpread(ptr.direction, 0f, 3f, 1f, 1f, yawBonus, pitchBonus)),
					owner = base.gameObject,
					damage = this.damageStat * this.damageCoefficient,
					crit = base.RollCrit(),
					damageColorIndex = DamageColorIndex.Void,
					ghostOriginPosition = cameraAimRay.muzzleOrigin,
					ghostOriginMuzzleIndex = base.FindModelChildIndex(cameraAimRay.originMuzzleName)
				};
				ProjectileManager.instance.FireProjectile(fireProjectileInfo);
			}
		}


		public override void FixedUpdate()
		{
			base.FixedUpdate();
			if(base.isAuthority)
			{
				if (base.characterBody.HasBuff(skillsDisabledBuffIndex) || inputBank.skill1.wasDown || inputBank.skill4.wasDown)
				{
					this.outer.SetNextStateToMain();
					return;
				}
				if(base.fixedAge >= duration)
                {
					if (activatorSkillSlot.stock <= 0)
					{
						this.outer.SetNextStateToMain();
						return;
					}
					if (!base.IsKeyDownAuthority() && base.fixedAge > duration)
					{
						FireLunarSpike(ref hasFiredSpikeAgain, Mathf.FloorToInt((float)activatorSkillSlot.maxStock / 2f), true);
						this.outer.SetNextStateToMain();
					}
				}
			}
		}

		public override InterruptPriority GetMinimumInterruptPriority()
		{
			return InterruptPriority.Skill;
		}
	}
}
