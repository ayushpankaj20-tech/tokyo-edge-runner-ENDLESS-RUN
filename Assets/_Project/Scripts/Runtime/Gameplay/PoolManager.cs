using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Runner
{    /// <summary>
    /// One pool per prefab for obstacles, coins and effects. Lives in the scene, so pools are
    /// rebuilt cleanly on restart. Released objects are parked, inactive, under this transform.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        public static PoolManager Instance { get; private set; }

        readonly Dictionary<GameObject, ObjectPool<PooledObject>> pools = new Dictionary<GameObject, ObjectPool<PooledObject>>();
        readonly List<IPoolable> poolables = new List<IPoolable>();

        public int Created { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static PoolManager GetOrCreate()
        {
            if (Instance) return Instance;
            return new GameObject("PoolManager").AddComponent<PoolManager>();
        }

        public PooledObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (!pools.TryGetValue(prefab, out var pool))
            {
                pool = CreatePool(prefab);
                pools[prefab] = pool;
            }
            var p = pool.Get();
            var t = p.transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(position, rotation);

            p.GetComponents(poolables);
            for (int i = 0; i < poolables.Count; i++) poolables[i].OnSpawned();
            poolables.Clear();
            return p;
        }

        ObjectPool<PooledObject> CreatePool(GameObject prefab)
        {
            ObjectPool<PooledObject> pool = null;
            pool = new ObjectPool<PooledObject>(
                createFunc: () =>
                {
                    var go = Instantiate(prefab, transform);
                    go.name = prefab.name;
                    var po = go.GetComponent<PooledObject>();
                    if (!po) po = go.AddComponent<PooledObject>();
                    po.Pool = pool;
                    go.SetActive(false);
                    Created++;
                    return po;
                },
                actionOnGet: po =>
                {
                    po.InPool = false;
                    po.gameObject.SetActive(true);
                },
                actionOnRelease: po =>
                {
                    po.InPool = true;
                    po.gameObject.SetActive(false);
                    po.transform.SetParent(transform, true);
                },
                actionOnDestroy: po => { if (po) Destroy(po.gameObject); },
                collectionCheck: false,
                defaultCapacity: 16,
                maxSize: 512);
            return pool;
        }
    }
}
