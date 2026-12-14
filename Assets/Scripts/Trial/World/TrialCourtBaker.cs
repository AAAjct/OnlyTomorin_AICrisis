#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomorinTrial
{
    public partial class TrialGame
    {
        [MenuItem("Tools/Tomorin/Bake current trial environment")]
        public static void BakeActiveCourt()
        {
            var scene=SceneManager.GetActiveScene();
            var game=FindAnyObjectByType<TrialGame>();
            if(!game || Application.isPlaying)return;
            if(game.scenery?.Root)throw new System.InvalidOperationException("This scene already has an editable environment.");
            game.scenery=new TrialWorld();
            game.scenery.Build(game.transform,game.surfaceShader,game.skyShader,game.initialLevel);
            game.scenery.SaveEnvironment(scene.name);
            var camera=Camera.main;
            if(camera)
            {
                bool fish=game.initialLevel==TrialLevel.BigFish;
                float start=game.initialLevel==TrialLevel.Anon?12:3;
                var angle=Quaternion.Euler(fish?12:10,0,0);
                camera.transform.SetPositionAndRotation(fish?TrialWorld.PierStart+Vector3.up*1.34f+angle*Vector3.back*3.65f:new Vector3(0,2.45f,start),angle);
                camera.nearClipPlane=.19f;camera.farClipPlane=180;camera.fieldOfView=fish?60:58;
                camera.clearFlags=CameraClearFlags.Skybox;
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }

    public sealed partial class TrialWorld
    {
        internal void SaveEnvironment(string level)
        {
            const string folder="Assets/Art/Courts";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Art","Courts");
            foreach(var point in Root.GetComponentsInChildren<Transform>(true).Reverse())
                if(point!=Root && point!=Gate.transform && point!=ArenaEntrance.transform && point.childCount==0 && point.GetComponents<Component>().Length==1)
                    Object.DestroyImmediate(point.gameObject);
            var path=folder+"/"+level+".asset";
            AssetDatabase.CreateAsset(Stone,path);
            foreach(var item in owned)if(item && item!=Stone)AssetDatabase.AddObjectToAsset(item,path);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
