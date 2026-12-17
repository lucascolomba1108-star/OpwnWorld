using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    internal abstract class FarmScreen
    {
        protected RectTransform root;
        protected GameObject stage;
        protected Camera camera;
        protected RenderTexture texture;

        protected abstract void ReleaseView();

        protected void SetupCamera(RectTransform viewport)
        {
            stage=new GameObject(viewport.name);
            stage.transform.position=Vector3.up*2300;

            camera=Prims.Empty(stage.transform,"Câmera",Vector3.zero).AddComponent<Camera>();
            camera.orthographic=true;
            camera.farClipPlane=100;
            camera.transform.localRotation=Quaternion.Euler(27,-18,0);
            camera.transform.localPosition=-camera.transform.forward*50;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=MaterialCache.Hex("#889B54");
            Canvas.ForceUpdateCanvases();
            float ratio=Mathf.Clamp(viewport.rect.width/Mathf.Max(1,viewport.rect.height),.25f,3);
            int edge=GraphicsQuality.PropDetail==2?720:GraphicsQuality.PropDetail==1?1080:1440;
            texture=new RenderTexture(Mathf.RoundToInt(edge*Mathf.Min(1,ratio)),Mathf.RoundToInt(edge/Mathf.Max(1,ratio)),16);
            camera.targetTexture=texture;
            viewport.gameObject.AddComponent<RawImage>().texture=texture;
        }

        public void End()
        {
            if(Atmosphere.Active!=null) Atmosphere.Active.FarmMotor(false);
            if(camera!=null) { camera.enabled=false; camera.targetTexture=null; }
            if(texture!=null) { texture.Release(); Object.Destroy(texture); }
            if(stage!=null) Object.Destroy(stage);
            ReleaseView();
            if(root!=null) Object.Destroy(root.gameObject);
        }
    }
}
