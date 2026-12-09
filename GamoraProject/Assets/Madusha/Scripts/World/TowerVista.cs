using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Madusha
{
    public sealed class TowerVista : MonoBehaviour
    {
        Material cloud;

        void Start()
        {
            var land = Terrain.activeTerrain;
            var gate = FindAnyObjectByType<Gamora.World.ArmyCampReturnGate>();
            if (!land || !gate) return;
            var origin = gate.transform.position;
            var clouds = GameObject.CreatePrimitive(PrimitiveType.Plane);
            clouds.name = "Clouds below the summit";
            clouds.transform.SetParent(transform, false);
            clouds.transform.position = new Vector3(0, origin.y - 4f, 0);
            clouds.transform.localScale = new Vector3(90, 1, 90);
            var collider = clouds.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            cloud = new Material(Resources.Load<Shader>(MadushaWorldFlow.Folder + "SummitClouds"));
            var surface = clouds.GetComponent<MeshRenderer>();
            surface.sharedMaterial = cloud;
            surface.shadowCastingMode = ShadowCastingMode.Off;

            var source = Resources.Load<GameObject>(MadushaWorldFlow.Folder + "Prologue_Rocks").GetComponentInChildren<MeshFilter>();
            var stone = source.GetComponent<MeshRenderer>().sharedMaterial;
            PlaceRock(new Vector3(83,-11,110), new Vector3(67,30,45), -25);
            PlaceRock(new Vector3(110,-13,105), new Vector3(43,23,36), 20);

            void PlaceRock(Vector3 basePoint, Vector3 size, float yaw)
            {
                var go = new GameObject("Summit outcrop");
                go.transform.SetParent(transform,true);
                var mesh = source.sharedMesh;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=stone;
                var b=mesh.bounds;
                go.transform.localScale=new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z);
                go.transform.rotation=Quaternion.Euler(0,yaw,0);
                go.transform.position=basePoint-go.transform.TransformVector(new Vector3(b.center.x,b.min.y,b.center.z));
            }
        }
        void OnDestroy(){if(cloud) Destroy(cloud);}
    }
}
