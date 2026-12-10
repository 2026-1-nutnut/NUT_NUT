using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed class MultiplayerRaidArt : ScriptableObject
    {
        public GameObject hideBoxModel;
        public GameObject humanModel;
        public GameObject squirrelModel;
        public RuntimeAnimatorController humanAnimations;
        public RuntimeAnimatorController squirrelAnimations;
        public GameObject lootModel;
        public ScriptableObject lootItem;
        public GameObject ringModel;
        public ScriptableObject ringItem;
        public GameObject batModel;
        public GameObject snareModel;
        public GameObject stickyTrapModel;
        public Texture2D batIcon;
        public Texture2D snareIcon;
        public Texture2D stickyTrapIcon;

        internal ScriptableObject ItemAt(int index) => index % 5 == 0 ? lootItem : ringItem;

        public GameObject CreateLoot(int index, Vector3 position, Transform parent)
        {
            bool radio = index % 5 == 0;
            var item = new GameObject(radio ? "휴대용 라디오" : "반지");
            item.SetActive(false);
            item.transform.SetParent(parent, false);
            foreach (Transform child in (radio ? lootModel : ringModel).transform)
                Instantiate(child.gameObject, item.transform, false);
            foreach (var script in item.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            foreach (var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            item.transform.position = position + Vector3.up * .05f;
            item.SetActive(true);
            return item;
        }
    }
}
