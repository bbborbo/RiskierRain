using R2API.Networking.Interfaces;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RainrotSharedUtils.Status
{
    public class SyncSetUpgradedShock : INetMessage
    {
        GameObject sender;
        float duration;
        public SyncSetUpgradedShock()
        {

        }
        public SyncSetUpgradedShock(GameObject sender, float duration)
        {
            this.sender = sender;
            this.duration = duration;
        }
        public void Serialize(NetworkWriter writer)
        {
            writer.Write(sender);
            writer.Write((double)duration);
        }
        public void Deserialize(NetworkReader reader)
        {
            this.sender = reader.ReadGameObject();
            this.duration = (float)reader.ReadDouble();
        }

        public void OnReceived()
        {
            if (!NetworkClient.active)
                return;

            if(sender.TryGetComponent(out SetStateOnHurt ssoh))
            {
                ShockUtilsModule.RpcSetUpgradedShock(ssoh, duration);
            }
        }

    }
}
