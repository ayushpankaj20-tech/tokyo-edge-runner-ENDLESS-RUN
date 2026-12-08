using UnityEngine;

namespace Runner
{
    /// <summary>Pooled one-shot particle effect: plays on spawn, returns itself to the pool when finished.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class FxAutoRelease : MonoBehaviour, IPoolable
    {
        ParticleSystem ps;

        void Awake() => ps = GetComponent<ParticleSystem>();

        public void OnSpawned()
        {
            if (!ps) ps = GetComponent<ParticleSystem>();
            ps.Clear(true);
            ps.Play(true);
        }

        void Update()
        {
            if (ps && !ps.IsAlive(true))
            {
                var po = GetComponent<PooledObject>();
                if (po) po.Release();
                else Destroy(gameObject);
            }
        }
    }
}
