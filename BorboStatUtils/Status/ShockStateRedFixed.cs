using EntityStates;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace RainrotSharedUtils.Status
{
    public class ShockStateRedFixed : ShockStateRed, SetStateOnHurt.ICustomState
	{
		public void SetCustomInfo(SetStateOnHurt.CustomStateInfo info)
		{
			this.shockDuration = info.duration;
		}
        public override void OnEnter()
        {
            this.stunVfxPrefab = new RoR2.AsyncManagement.EntityStateGameObject(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC3_Drones.ShockedEffectRed_prefab);// Addressables.LoadAssetAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC3_Drones.ShockedEffectRed_prefab).WaitForCompletion();
            base.OnEnter();
        }
    }
}
