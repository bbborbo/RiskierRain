using RoR2;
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

        public void SpewChunks(Vector3 origin)
        {
            if (spewed == true)
                return;
            spewed = true;

            Destroy(this);
        }
    }
}
