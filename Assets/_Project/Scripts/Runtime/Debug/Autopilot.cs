using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Plays the game by itself: used for dev-log footage and long soak runs that prove the
    /// generated track is always passable. Reads the obstacles ahead in every lane, then jumps,
    /// slides or switches lane in time. With <see cref="avoidObstacles"/> off it just moves at random.
    /// </summary>
    public class Autopilot : MonoBehaviour
    {
        public PlayerController player;
        public bool avoidObstacles = true;
        [Tooltip("Steer towards coin lines when the way is clear.")]
        public bool chaseCoins = true;
        [Tooltip("Random-mode timing.")]
        public float minInterval = 0.5f, maxInterval = 1.3f;

        float timer;
        readonly Obstacle[] near = new Obstacle[3];
        readonly float[] dist = new float[3];

        void Update()
        {
            if (!player || !player.IsAlive) return;
            if (!avoidObstacles)
            {
                RandomMove();
                return;
            }

            float v = Mathf.Max(player.CurrentForwardSpeed, 1f);
            float pz = player.transform.position.z;
            for (int i = 0; i < 3; i++) { near[i] = null; dist[i] = float.PositiveInfinity; }

            foreach (var o in Obstacle.Active)
            {
                float oz = o.transform.position.z;
                float back = oz + o.halfDepth - pz;
                if (back < -0.6f) continue;
                int li = o.Lane + 1;
                if (li < 0 || li > 2) continue;
                float front = Mathf.Max(0f, oz - o.halfDepth - pz);
                if (o.kind == ObstacleKind.Moving) front *= v / (v + 9f); // closes faster
                if (front < dist[li]) { dist[li] = front; near[li] = o; }
            }

            int cur = player.Lane + 1;
            float horizon = v * 0.9f + 6f;
            var ob = near[cur];

            if (ob && dist[cur] < horizon && ob.BlocksLane)
            {
                int best = BestLane(cur, horizon);
                if (best < cur) player.MoveLeft();
                else if (best > cur) player.MoveRight();
                return;
            }

            if (ob && ob.kind == ObstacleKind.LowBarrier && dist[cur] < v * 0.3f + 1f && player.IsGrounded) player.Jump();
            else if (ob && ob.kind == ObstacleKind.HighBar && dist[cur] < v * 0.22f + 0.6f && !player.IsSliding) player.Slide();
            else if (chaseCoins && (!ob || dist[cur] > horizon)) ChaseCoins(cur, pz, horizon);
        }

        int BestLane(int cur, float horizon)
        {
            int best = cur;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 3; i++)
            {
                int step = Mathf.Abs(i - cur);
                if (step == 0) continue;
                // Passing through the middle lane: it must not be blocked right now either.
                if (step == 2 && near[1] && near[1].BlocksLane && dist[1] < 3f) continue;
                float s;
                if (!near[i] || dist[i] > horizon) s = 1000f;
                else if (!near[i].BlocksLane) s = 500f + dist[i];
                else s = dist[i];
                s -= step * 5f;
                if (s > bestScore) { bestScore = s; best = i; }
            }
            return best;
        }

        void ChaseCoins(int cur, float pz, float horizon)
        {
            Transform target = null;
            float bestDz = horizon;
            foreach (var pk in PowerUpPickup.Active) // power-ups first
            {
                float dz = pk.transform.position.z - pz;
                if (dz < 2f || dz > bestDz) continue;
                bestDz = dz;
                target = pk.transform;
            }
            if (!target)
            {
                foreach (var c in Coin.Active)
                {
                    float dz = c.transform.position.z - pz;
                    if (dz < 2f || dz > bestDz) continue;
                    bestDz = dz;
                    target = c.transform;
                }
            }
            if (!target) return;
            int lane = Mathf.RoundToInt(target.position.x / player.laneWidth) + 1;
            if (lane < 0 || lane > 2 || lane == cur) return;
            int next = cur + (lane > cur ? 1 : -1);
            if (near[next] && near[next].BlocksLane && dist[next] < horizon) return;
            if (lane > cur) player.MoveRight(); else player.MoveLeft();
        }

        void RandomMove()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(minInterval, maxInterval);
            int r = Random.Range(0, 10);
            if (r < 3) player.MoveLeft();
            else if (r < 6) player.MoveRight();
            else if (r < 8) player.Jump();
            else player.Slide();
        }
    }
}
