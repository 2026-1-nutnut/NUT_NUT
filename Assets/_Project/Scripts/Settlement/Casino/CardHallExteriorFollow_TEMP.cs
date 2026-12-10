using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// TEMP: 카지노 바깥 부품(문 '들어가기', 랜턴 2개, 입구 충돌체, 나오는 곳)을 건물 모델(AcornCardHall)에 맞춰 둔다.
// 건물 모델만 옮기거나 돌리면 나머지가 프리팹 안 원래 배치(모델 기준)를 지키며 따라온다. 에디터에서 끌 때도 바로 따라온다.
// 실내(Velvet lounge)는 건드리지 않는다(마을 밖에 따로 있는 방). 카지노 프리팹 파일은 고치지 않고 씬 오버라이드로만 바꾼다.
[ExecuteAlways]
public class CardHallExteriorFollow_TEMP : MonoBehaviour
{
    [Tooltip("카지노 프리팹 맨 위(Acorn Card Hall).")]
    [SerializeField] private Transform hallRoot;
    [SerializeField] private string modelName = "AcornCardHall";

    // 프리팹 안 원래 배치(맨 위 기준). 원래 건물 모델은 (0,0,0)에서 Y 90도.
    private static readonly Quaternion ModelDefaultRotation = Quaternion.Euler(0f, 90f, 0f);

    private struct Part
    {
        public string name;
        public Vector3 position;
        public Quaternion rotation;
    }

    private static readonly Part[] Parts =
    {
        new Part { name = "들어가기", position = new Vector3(3.15f, 0f, 0f), rotation = Quaternion.identity },
        new Part { name = "Porch lantern west", position = new Vector3(3.38f, 1.97f, -1.14f), rotation = Quaternion.identity },
        new Part { name = "Porch lantern east", position = new Vector3(3.38f, 1.97f, 1.14f), rotation = Quaternion.identity },
        new Part { name = "Vestibule collision", position = Vector3.zero, rotation = Quaternion.identity },
        new Part { name = "Return to plaza", position = new Vector3(4f, 0.102040485f, 0f), rotation = Quaternion.Euler(0f, 90f, 0f) },
    };

    private void OnEnable() => Align();

    private void Update() => Align();

    private void Align()
    {
        if (hallRoot == null)
        {
            return;
        }

        Transform model = hallRoot.Find(modelName);
        if (model == null)
        {
            return;
        }

        Quaternion turn = model.localRotation * Quaternion.Inverse(ModelDefaultRotation);
        turn = Quaternion.Euler(0f, turn.eulerAngles.y, 0f); // 수평 회전만 따른다
        Vector3 offset = model.localPosition;

        foreach (Part part in Parts)
        {
            Transform target = hallRoot.Find(part.name);
            if (target == null)
            {
                continue;
            }

            Vector3 position = offset + turn * part.position;
            Quaternion rotation = turn * part.rotation;
            if ((target.localPosition - position).sqrMagnitude < 1e-8f && Quaternion.Angle(target.localRotation, rotation) < 0.01f)
            {
                continue;
            }

            target.localPosition = position;
            target.localRotation = rotation;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
            }
#endif
        }
    }
}
