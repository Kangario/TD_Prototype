using System.Collections.Generic;
using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class FarmGame : MonoBehaviour
    {
        public Farm Entity { get; private set; }

        internal void Bind(Farm farm)
        {
            Entity = farm;
            name = farm.Id;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * .58f;
            box.size = new Vector3(Farm.Size, 1.16f, Farm.Size);
            farm.Combat.Died += Remove;
        }

        private void Remove()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Entity != null) Entity.Combat.Died -= Remove;
        }

        // All plots, including the placement preview, share a single vertex-coloured mesh.
        internal static Mesh MakeMesh()
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var faces = new List<int>();
            void Box(float x, float y, float z, float width, float height, float depth, int rgb, float tilt = 0)
            {
                var center = new Vector3(x,y,z);
                var rotation = Quaternion.Euler(0,0,tilt);
                var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                var a = Vector3.right * (width / 2);
                var b = Vector3.up * (height / 2);
                var c = Vector3.forward * (depth / 2);
                void Face(Vector3 offset, Vector3 u, Vector3 v)
                {
                    int i = vertices.Count;
                    vertices.Add(center + rotation * (offset - u - v));
                    vertices.Add(center + rotation * (offset + u - v));
                    vertices.Add(center + rotation * (offset + u + v));
                    vertices.Add(center + rotation * (offset - u + v));
                    for (int j = 0; j < 4; j++) colors.Add(color);
                    faces.Add(i); faces.Add(i+1); faces.Add(i+2);
                    faces.Add(i); faces.Add(i+2); faces.Add(i+3);
                }
                Face(a,b,c); Face(-a,c,b);
                Face(b,c,a); Face(-b,a,c);
                Face(c,a,b); Face(-c,b,a);
            }

            const int timber = 0x62371e, straw = 0xd79326, rail = 0xb67538;
            Box(0,.045f,0,3,.13f,3,0x70502a);
            Box(0,.12f,0,2.94f,.06f,2.94f,0x708738);
            // Plaster walls, timber framing and pitched red roof.
            Box(-.59f,.63f,.62f,1.24f,.96f,1.12f,0xeabc77);
            Box(-.6f,.51f,.04f,.42f,.74f,.06f,timber);
            Box(-.53f,.51f,-.01f,.065f,.065f,.045f,0xffcf4a);
            Box(-.02f,.68f,.59f,.15f,.36f,.4f,0xffc149);
            Box(-.59f,1.17f,.62f,.78f,.28f,1.13f,0xd69c55);
            Box(-.59f,1.39f,.62f,.39f,.2f,1.13f,timber);
            foreach (int side in new[]{ -1,1 })
            {
                Box(-.59f+side*.58f,.63f,.03f,.1f,1,.1f,timber);
                Box(-.59f+side*.37f,1.29f,.62f,.97f,.14f,1.43f,side < 0 ? 0xa33119 : 0xd95123,-side*36);
                Box(side*1.42f,.4f,0,.07f,.11f,2.84f,rail);
                Box(0,.4f,side*1.42f,2.84f,.11f,.07f,rail);
                for (int i=-2;i<=2;i++)
                {
                    Box(side*1.42f,.36f,i*.71f,.12f,.54f,.12f,timber);
                    if (i > -2 && i < 2) Box(i*.71f,.36f,side*1.42f,.12f,.54f,.12f,timber);
                }
            }
            Box(-.59f,1.59f,.62f,.15f,.15f,1.45f,0x863217);
            Box(-.98f,1.56f,.96f,.22f,.63f,.23f,0x714734);
            Box(-.98f,1.86f,.96f,.28f,.1f,.28f,timber);
            // Wheat furrows and two tied hay bales.
            for (int i = 0; i < 3; i++)
            {
                float x = .36f + .38f*i;
                Box(x,.18f,0,.29f,.08f,2.58f,timber);
                for (int j = 0; j < 9; j++)
                {
                    float z = j*.28f - 1.12f;
                    float h = .38f + .06f*((i+j)%3);
                    Box(x,.32f,z,.2f,.31f,.2f,0xb48221);
                    Box(x,h+.075f,z,.235f,.18f,.23f,j%2==0 ? 0xf9cf4a : 0xf2ad23, i*6-6);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                float x = -.98f + .65f*i;
                Box(x,.35f,-.87f,.53f,.39f,.62f,straw);
                Box(x,.35f,-.87f,.07f,.41f,.64f,timber);
            }
            var mesh = new Mesh { name = "Farm plot" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
