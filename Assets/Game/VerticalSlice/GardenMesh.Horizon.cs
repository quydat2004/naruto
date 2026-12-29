using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace NarutoGame.VerticalSlice
{
    // A single vertex-coloured backdrop per outer village, beyond its navigable rim.
    internal sealed partial class GardenMesh
    {
        void Crag(Vector3 basePoint, float radius, float height, int shade, int light, bool alpine)
        {
            const int sides = 21;
            var tilt = new Vector3(R(-.35f,.35f),0,R(-.25f,.25f));
            var ribs = new float[sides];
            for (int i=0;i<sides;i++) ribs[i]=R(.62f,1.2f);
            int start=_vertices.Count;
            for (int row=0;row<=12;row++)
            {
                float t=row/12f;
                float span = alpine ? Pow(1-t,1.13f) : row==12 ? 0 : 1-.24f*t;
                float shelf = alpine ? 1f : row%3==0 ? 1.07f : .96f;
                for (int k=0;k<sides;k++)
                {
                    var outwards=Dir(2*PI*k/sides);
                    var p=basePoint+radius*(tilt*t+outwards*(span*ribs[k]*shelf*R(.9f,1.08f)));
                    p.y += height*(t + (row==12 ? 0 : R(-.031f,.031f)));
                    var normal=(outwards+up*(alpine?.48f:.18f)+tilt).normalized;
                    var pigment=Color.Lerp(Ink(shade),Ink(light),t*R(.68f,1.18f));
                    if (alpine && t > .73f+.17f*Sin(3*k))
                        pigment=Color.Lerp(Ink(0x7795c7),Ink(0xe3f2ff),t*t);
                    Point(p,normal,pigment*(row%3==1?.76f:1f),0);
                }
            }
            // Blend each face normal with the radial normal to define the ridges.
            for (int row=0;row<12;row++)
            {
                int a=start+row*sides;
                for (int k=0;k<sides;k++)
                {
                    int left=a+k, next=a+(k+1)%sides;
                    Facet(left,left+sides,next);
                    if (row<11) Facet(next,left+sides,next+sides);
                }
            }
        }

        void Facet(int a,int b,int c)
        {
            var n=Cross(_vertices[b]-_vertices[a],_vertices[c]-_vertices[a]).normalized;
            int Corner(int i) => Point(_vertices[i],Lerp(_normals[i],n,.72f).normalized,_colors[i],0);
            Tri(Corner(a),Corner(b),Corner(c));
        }

        void SignalTower(Vector3 p, float h, bool harbor)
        {
            int wall=harbor?0xe4cab0:0x425672, rim=harbor?0xb8382a:0x263746;
            Limb(p,p+up*h,5,2.6f,wall,10);
            for (int i=1;i<=4;i++)
            {
                var at=p+up*(h*i/4);
                float r=5.2f-i*.48f;
                Limb(at-up*1.55f,at,r,r,rim,10);
                Limb(at,at+up*.67f,r+.12f,r+.12f,harbor?0xffd182:0x83e9ff,10);
            }
            var top=p+up*h;
            Limb(top,top+up*1.3f,5.1f,5.1f,rim,12);
            Limb(top+up,top+up*5,2.8f,2.8f,0xffd88e,10);
            Limb(top+up*5,top+up*8,4.5f,.36f,rim,10);
            Limb(top+up*7,top+up*11,.32f,.16f,wall);
            for (int i=0;i<8;i++)
            {
                var pillar = top+Dir(PI*i/4)*2.93f;
                Limb(pillar,pillar+up*5,.21f,.21f,rim,4);
            }
        }

        public Mesh Horizon(string id)
        {
            if (id=="Ame")
            {
                Vector3 previous=zero;
                for (int k=-7;k<=7;k++)
                {
                    var root=new Vector3(k*13,-9,R(111,153));
                    float height=R(22,52);
                    SignalTower(root,height,false);
                    Limb(root+right*6,root+right*6+up*(height+6),1.8f,.9f,0x85504b);
                    var pipe=root+up*16;
                    if (k>-7) Limb(previous,pipe,1.1f,1.1f,0x90675a);
                    previous=pipe;
                }
            }
            else if (id=="Kiri")
            {
                for (int k=-5;k<=5;k++)
                {
                    var p=new Vector3(k*19,-11,R(119,147));
                    Crag(p,R(12,19),k==0?17:R(16,38),0x283f59,0x378475,false);
                }
                var island=new Vector3(2,-12,110);
                Crag(island,17,19,0x22364a,0x4b806c,false);
                SignalTower(island+up*15,22,true);
            }
            else if (id=="Kumo")
            {
                for (int k=-6;k<=6;k++)
                    Crag(new Vector3(k*19,-19,R(134,165)),R(32,55),R(55,83),0x263451,0x617699,true);
            }
            else
            {
                bool desert=id=="Suna";
                for (int k=-9;k<=9;k++)
                {
                    var p=new Vector3(k*13,-12,R(125,149));
                    float height=R(43,68);
                    Crag(p,R(11,23),height,desert?0x964033:0x533035,desert?0xffb464:0xe98054,false);
                    if (k%3==0) Crag(p+right*5,8,height+8,0x633335,0xff9863,false);
                }
            }
            return Finish(id+" skyline");
        }
    }
}
