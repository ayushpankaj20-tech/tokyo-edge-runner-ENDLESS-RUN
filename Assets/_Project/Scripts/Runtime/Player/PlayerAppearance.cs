using UnityEngine;

namespace Runner
{
    /// <summary>
    /// The runner's look is a swappable "skin": any prefab dropped into <see cref="skins"/> is spawned
    /// under the player's Visual transform. Gameplay (collider, lanes, jump, slide) never changes.
    /// A skin can be a mesh, a rigged character with an Animator (picked up automatically, parameters:
    /// Speed, Grounded, Sliding, Jump, Slide, Dead), or a sprite billboard. Swap at runtime with Next().
    /// </summary>
    public class PlayerAppearance : MonoBehaviour
    {
        public PlayerController player;
        public GameObject[] skins;
        public string[] skinNames;

        const string Key = "runner.skin";

        public static int Selected
        {
            get => PlayerPrefs.GetInt(Key, 0);
            set { PlayerPrefs.SetInt(Key, value); PlayerPrefs.Save(); }
        }

        public GameObject Current { get; private set; }
        public int CurrentIndex { get; private set; }
        public int Count => skins == null ? 0 : skins.Length;

        public string NameOf(int i)
        {
            if (skinNames != null && i >= 0 && i < skinNames.Length && !string.IsNullOrEmpty(skinNames[i])) return skinNames[i];
            return i >= 0 && i < Count && skins[i] ? skins[i].name : "?";
        }

        void Awake()
        {
            if (!player) player = GetComponent<PlayerController>();
            Apply(Selected);
        }

        public void Next(int dir) => Apply(CurrentIndex + dir);

        public void Apply(int index)
        {
            if (Count == 0 || !player || !player.visual) return;
            index = ((index % Count) + Count) % Count;
            if (!skins[index]) return;

            for (int i = player.visual.childCount - 1; i >= 0; i--)
            {
                var child = player.visual.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            Current = Instantiate(skins[index], player.visual, false);
            Current.name = skins[index].name;
            var anim = Current.GetComponentInChildren<Animator>();
            player.animator = anim;
            player.skinAnimatesItself = Current.GetComponentInChildren<PixelSpriteSkin>() != null;
            CurrentIndex = index;
            Selected = index;
        }
    }
}
