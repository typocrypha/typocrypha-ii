using UnityEditor;
using UnityEditor.UI;

[CustomEditor(typeof(SkewedImage), true)]
[CanEditMultipleObjects]
public class SkewedImageInspector : ImageEditor
{
    SerializedProperty bottomLeftOffset;
    SerializedProperty topLeftOffset;
    SerializedProperty bottomRightOffset;
    SerializedProperty topRightOffset;

    protected override void OnEnable()
    {
        base.OnEnable();
        bottomLeftOffset = serializedObject.FindProperty("bottomLeftOffset");
        topLeftOffset = serializedObject.FindProperty("topLeftOffset");
        bottomRightOffset = serializedObject.FindProperty("bottomRightOffset");
        topRightOffset = serializedObject.FindProperty("topRightOffset");

    }
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        serializedObject.Update();
        EditorGUILayout.Space();
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(bottomLeftOffset);
        EditorGUILayout.PropertyField(topLeftOffset);
        EditorGUILayout.PropertyField(bottomRightOffset);
        EditorGUILayout.PropertyField(topRightOffset);
        serializedObject.ApplyModifiedProperties();
    }
}
