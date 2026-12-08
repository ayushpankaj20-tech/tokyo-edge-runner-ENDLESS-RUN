using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Oncoming hover van: parked until the player is within <see cref="activationDistance"/>,
    /// then drives towards the player down its lane.
    /// </summary>
    public class MovingObstacle : MonoBehaviour, IPoolable
    {
        public float speed = 9f;
        public float activationDistance = 90f;

        public bool IsMoving { get; private set; }

        public void OnSpawned() => IsMoving = false;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm && gm.State != GameState.Running) return;

            if (!IsMoving)
            {
                var player = PlayerController.Current;
                if (!player || transform.position.z - player.transform.position.z > activationDistance) return;
                IsMoving = true;
            }
            transform.position += Vector3.back * (speed * Time.deltaTime);
        }
    }
}
