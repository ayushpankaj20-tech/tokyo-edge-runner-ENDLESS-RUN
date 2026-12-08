using UnityEngine;
using UnityEngine.Pool;

namespace Runner
{
    /// <summary>Implement on pooled prefabs to reset state each time they are taken from the pool.</summary>
    public interface IPoolable
    {
        void OnSpawned();
    }

    /// <summary>Added to every pooled instance; knows which pool to return to.</summary>
    public class PooledObject : MonoBehaviour
    {
        internal ObjectPool<PooledObject> Pool;
        public bool InPool { get; internal set; }

        public void Release()
        {
            if (InPool) return;
            if (Pool != null) Pool.Release(this);
            else Destroy(gameObject);
        }
    }
}
