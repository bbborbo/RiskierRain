using RoR2;
using SwanSongExtended.Items;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;

namespace SwanSongExtended.Components
{
    public class GoldChunksOnPrint : MonoBehaviour
    {
        public float goldValue;
        public int chunkCount;
        bool spewed = false;
        public float spewDelay = -1f;
        float spewAge = 0f;

        public void SpewChunks(Vector3 origin)
        {
            if (spewed == true)
                return;
            spewed = true;
            LifeSavings.SpewChunks(origin, chunkCount, goldValue);

            Destroy(this);
        }
        public void FixedUpdate()
        {
            if(spewDelay > 0)
            {
                spewAge += Time.fixedDeltaTime;
                if (spewAge < spewDelay)
                    return;
                SpewChunks(transform.position);
            }
        }
    }
}
