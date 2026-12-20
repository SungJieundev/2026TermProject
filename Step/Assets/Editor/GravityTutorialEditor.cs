using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GravityTutorial))]
public sealed class GravityTutorialEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "steps");

        SerializedProperty steps = serializedObject.FindProperty("steps");
        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"안내 목록 ({steps.arraySize}개)", EditorStyles.boldLabel);
        SerializedProperty size = steps.FindPropertyRelative("Array.size");
        EditorGUILayout.PropertyField(size, new GUIContent("안내 개수"));

        for (int i = 0; i < steps.arraySize; i++)
        {
            SerializedProperty step = steps.GetArrayElementAtIndex(i);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"안내 {i + 1}", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(step.FindPropertyRelative("showAtX"), new GUIContent("표시 위치 X"));
                EditorGUILayout.PropertyField(step.FindPropertyRelative("title"), new GUIContent("제목"));
                EditorGUILayout.PropertyField(step.FindPropertyRelative("body"), new GUIContent("본문"));
            }
        }

        serializedObject.ApplyModifiedProperties();
    }
}
