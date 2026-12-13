using UnityEngine;

namespace SolarFlight
{
    public enum PickupType
    {
        CrystalDiamond,
        BoostPad
    }

    public class PickupItem : MonoBehaviour
    {
        public PickupType pickupType = PickupType.CrystalDiamond;
        private bool _collected;

        public void ResetPickup()
        {
            _collected = false;
            gameObject.SetActive(true);
        }

        public void Collect()
        {
            if (_collected) return;
            _collected = true;

            if (pickupType == PickupType.CrystalDiamond)
            {
                SolarGameManager.Instance?.AddCrystalPickup();
                SolarGameManager.Instance?.player?.PlayPickupBurst();
                gameObject.SetActive(false);
            }
            else
            {
                SolarGameManager.Instance?.AddBoostPadPickup();
                // Keep boost pad platform visible after triggering
            }
        }
    }
}
