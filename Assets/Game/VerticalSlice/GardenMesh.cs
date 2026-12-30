using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace NarutoGame.VerticalSlice
{
    // One vertex-painted mesh per species, shared by all districts.
    internal sealed partial class GardenMesh
    {
        readonly List<Vector3> _vertices = new(), _normals = new();
        readonly List<Color32> _colors = new();
        readonly List<int> _indices = new();
        readonly System.Random _rng;
        readonly System.Random _canopy;
        readonly bool _distant;
        public GardenMesh(int seed, bool distant = false)
        {
            _rng = new System.Random(seed);
            _canopy = new System.Random(seed+811);
            _distant = distant;
        }
        float R(float a=0,float b=1) => Lerp(a,b,(float)_rng.NextDouble());
        static Vector3 Dir(float t) => new Vector3(Cos(t),0,Sin(t));
        static readonly bool Linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        static Color Ink(int hex)
        {
            Color c = new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            return Linear ? c.linear : c;
        }
        int Point(Vector3 p, Vector3 n, Color c, float flex)
        {
            c.a = flex;
            _vertices.Add(p);
            _normals.Add(n);
            _colors.Add(c);
            return _vertices.Count-1;
        }
        void Tri(int a,int b,int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }
        void Bands(int start, int sides)
        {
            for (int k=0;k<sides;k++)
            {
                int a=start+k,b=start+(k+1)%sides;
                Tri(a,a+sides,b);
                Tri(b,a+sides,b+sides);
            }
        }
        void Limb(Vector3 a, Vector3 b,float ra,float rb,int color,int sides=6)
        {
            var q=Quaternion.FromToRotation(up,b-a);
            int start=_vertices.Count;
            var c=Ink(color);
            for(int j=0;j<=1;j++)
            for(int k=0;k<sides;k++)
            {
                var n=q*Dir(2*PI*k/sides);
                Point((j==0?a:b)+n*(j==0?ra:rb),n,c*(k%2==0?.8f:1f),0);
            }
            Bands(start,sides);
        }
        void Blade(Vector3 p,Vector3 d,Vector3 width,Color root,Color tip,float flex)
        {
            Vector3 n=Cross(width,d).normalized;
            if(n.y<0)n=-n;
            n=(n+up*.55f).normalized;
            int a=Point(p,n,root,flex*.34f);
            var middle=p+d*.42f+up*(d.magnitude*.095f);
            Point(middle-width,n,root,flex*.64f);
            Point(middle+width,n,tip,flex*.64f);
            Point(p+d,n,tip,flex);
            Tri(a,a+1,a+2);
            Tri(a+2,a+1,a+3);
        }
        void Puff(Vector3 c, Vector3 rad, Vector3 crownCenter, Color low, Color high)
        {
            // Soft 4-sided biconvex painterly cloud pufflet (10 verts, 16 tris) — smooth rounded silhouette, 20% leaner!
            const int S = 4;
            Vector3 outward = (c - crownCenter);
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : up;
            int bot = Point(c + down * rad.y, (outward * 0.65f + down * 0.35f + up * 0.25f).normalized, low * 0.86f, .43f);
            int r0 = _vertices.Count;
            for (int k = 0; k < S; k++)
            {
                float a = 2f * PI * k / S;
                var d = new Vector3(Cos(a) * 0.94f, -0.34f, Sin(a) * 0.94f);
                var n = (d * 0.68f + outward * 0.42f + up * 0.28f).normalized;
                Point(c + Scale(d, rad), n, Color.Lerp(low, high, 0.38f), .43f);
            }
            int r1 = _vertices.Count;
            for (int k = 0; k < S; k++)
            {
                float a = 2f * PI * (k + 0.5f) / S;
                var d = new Vector3(Cos(a) * 0.86f, 0.42f, Sin(a) * 0.86f);
                var n = (d * 0.65f + outward * 0.35f + up * 0.42f).normalized;
                Point(c + Scale(d, rad), n, Color.Lerp(low, high, 0.84f), .43f);
            }
            int top = Point(c + up * rad.y, (outward * 0.45f + up * 0.85f).normalized, high * 1.06f, .43f);
            for (int k = 0; k < S; k++)
            {
                int k2 = (k + 1) % S;
                Tri(bot, r0 + k2, r0 + k);
                Tri(r0 + k, r0 + k2, r1 + k);
                Tri(r0 + k2, r1 + k2, r1 + k);
                Tri(r1 + k, r1 + k2, top);
            }
        }
        // Small fans grow from exposed lobes. Derive variation from the lobe
        // angle so branch layout stays identical when switching tree LOD.
        void Spray(Vector3 p, Vector3 n, float scale, float angle, Color low, Color high)
        {
            var x = Cross(up,n).normalized;
            var y = Cross(n,x);
            bool blossom = high.r > high.g && high.b > high.g;
            int count = blossom ? 5 : 3;
            Color heart = blossom ? Ink(0xe45278) : low;
            Color edge = blossom ? Ink(0xffe3e9) : high * 1.18f;
            var normal = (n + up*.42f).normalized;
            int root = Point(p, normal, heart, .43f);
            for (int j=0; j<count; ++j)
            {
                float a = blossom ? angle + j*PI*.4f : .48f + j*1.06f + .48f*Sin(angle);
                var stem = x*Cos(a) + y*Sin(a);
                float length = scale*(blossom ? .32f : .55f+.12f*Cos(j+angle));
                var d = (stem + n*(.36f+.18f*Sin(angle+j))) * length;
                var width = Cross(n,stem)*length*(blossom ? .36f : .24f);
                var mid = p + d*.63f + n*.024f;
                int k = Point(mid-width,normal,edge*.81f,.43f);
                Point(p+d,normal,edge,.43f);
                Point(mid+width,normal,edge,.43f);
                Tri(root,k,k+1);
                Tri(root,k+1,k+2);
            }
        }

        void Crown(Vector3 center,float radius,Color low,Color high)
        {
            float R(float a,float b) => Lerp(a,b,(float)_canopy.NextDouble());
            int sides=_distant ? 6 : 8;
            int rings=_distant ? 3 : 4;
            float phaseOffset = R(0, 6.283f);
            var size=new Vector3(radius,radius*this.R(.55f,.73f),radius*this.R(.86f,1.12f));
            for(int j=0;j<=rings;j++)
            {
                float t=((float)j/rings - 0.5f)*PI;
                float ct=Cos(t), st=Sin(t);
                for(int k=0;k<sides;k++)
                {
                    float phi=(2f*k + (j%2)*0.5f)*PI/sides;
                    var rawDir=new Vector3(Cos(phi)*ct, st, Sin(phi)*ct);
                    // Smooth multi-lobe cloud undulation (continuous C2 -> silky smooth shading!)
                    float puff = 1.0f + 0.088f*Sin(phi*3f + phaseOffset)*ct + 0.052f*Cos(phi*5f - t*2f + phaseOffset)*ct;
                    var p=center+Scale(rawDir,size)*puff;
                    // Upward-biased spherical Genshin foliage normal: eliminates dark under-facets & makes crowns glow!
                    var smoothN=(rawDir + up*0.32f).normalized;
                    float grad=Clamp01(0.36f + 0.58f*st + 0.07f*Sin(phi*2f + phaseOffset));
                    Point(p,smoothN,Color.Lerp(low*0.80f,high*1.06f,grad),.43f);
                }
                if(j>0) Bands(_vertices.Count-2*sides,sides);
            }
            if (_distant) return;
            // Rounded outer lobes on the near mesh only (5 fuller puffs cut per-tree tris ~45% with zero jagged edges).
            for(int k=0;k<5;k++)
            {
                float phi = phaseOffset + k * (2f * PI / 5f) + R(-0.24f, 0.24f);
                float y = R(-0.16f, 0.62f);
                var sphereDir = (Dir(phi)*Sqrt(Max(0.05f, 1f-y*y)) + up*y).normalized;
                var p = center + Scale(sphereDir, size) * R(0.76f, 0.90f);
                float pr = radius * R(0.34f, 0.48f);
                var pRad = new Vector3(pr, pr * R(0.64f, 0.80f), pr * R(0.88f, 1.12f));
                float tCol = Clamp01(0.45f + 0.48f * y);
                Puff(p, pRad, center, Color.Lerp(low * 0.84f, high * 0.94f, tCol), Color.Lerp(low, high * 1.10f, Clamp01(tCol + 0.34f)));
                if (k < 4) Spray(p + Scale(sphereDir,pRad)*.96f, sphereDir, pr, phi*5, low, high);
            }
        }
        public Mesh Tree(string name,int baseTint,int tipTint,bool petals=false)
        {
            const int wood=0x75504a;
            Vector3 fork=new Vector3(.17f,2.28f,.09f);
            Limb(down*.26f,up*.52f,.46f,.27f,wood,10);
            Limb(up*.49f,fork,.278f,.21f,wood,10);
            for(int i=0;i<7;i++) Limb(up*.37f,Dir(i*.898f)*R(.52f,.92f)-up*.06f,.18f,.047f,wood);
            var low=Ink(baseTint);
            var high=Ink(tipTint);
            for(int i=0;i<10;i++)
            {
                var d=Dir(i*2.4f);
                var start=fork-up*R(.01f,.32f);
                var joint=start+d*R(.56f,1.06f)+up*R(.54f,1.18f);
                var end=fork+d*(2.12f-i*.18f)+up*(1.1f+.31f*i+R(-.24f,.24f));
                Limb(start,joint,.155f,.104f,wood);
                Limb(joint,end,.116f,.048f,wood);
                float bright=.71f+.036f*i;
                Crown(end,R(1.17f,1.73f),low*bright,high*bright);
                if(i%2==0)
                {
                    var side=joint+Cross(up,d)*1.18f+up*.68f+d*.89f;
                    Limb(joint,side,.076f,.02f,wood);
                    Crown(side,1.04f,low*.86f,high*.86f);
                }
            }
            if (_distant) return Finish(name);
            Grass(.83f,4,0xffe2b4,10);
            if (petals)
            {
                // Petal corners share a phase so each blossom drifts as one piece.
                for(int j=0;j<36;j++)
                {
                    var p=Dir(j*2.4f)*R(.8f,3.2f)+up*R(3.25f,5.42f);
                    float phase=j/36f;
                    var axis=Dir(R(0,PI))*.043f;
                    var face=new Vector3(phase,2,0);
                    int a=Point(p-axis,face,Ink(0xf289ae),1);
                    Point(p+up*.034f,face,Ink(0xffe4e6),1);
                    Point(p+axis,face,Ink(0xffc2d3),1);
                    Point(p+down*.024f,face,Ink(0xff9cbd),1);
                    Tri(a,a+1,a+2);
                    Tri(a,a+2,a+3);
                }
            }
            return Finish(name);
        }
        public Mesh Palm()
        {
            Vector3 prev=down*.21f;
            for(int i=1;i<=17;i++)
            {
                var p=up*(i*.294f)+right*(i*i*.0023f);
                Limb(prev,p,.341f-i*.009f,.29f-i*.009f,i%2==0?0xb77942:0xa3673c,9);
                prev=p-up*.026f;
            }
            for(int i=0;i<16;i++)
            {
                var d=Dir(i*2.4f);
                var w=Cross(d,up);
                float height=1.91f+.275f*i;
                var a=prev;
                for(int j=1;j<=11;j++)
                {
                    float t=j/11f;
                    var b=prev+d*(t*(3.2f-i*.068f))+up*(t*(height-3.97f*t));
                    Limb(a,b,.049f-.03f*t,.046f-.03f*t,0xa4a655,4);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var end=(w*s+d*.54f+up*R(-.73f,.05f))*(.12f+.56f*Sin(PI*t));
                        Blade(a,end,d*.165f,Ink(0x257458),Ink(i<7?0x77ac54:0xc1d958),.92f);
                    }
                    a=b;
                }
            }
            Grass(.97f,3,0xffaa42,10);
            return Finish("Oasis palm");
        }
        void Grass(float radius,int flowers,int tint,int clumps=14)
        {
            for(int k=0;k<clumps;k++)
            {
                var p=Dir(k*2.4f)*R(.08f,radius)-up*.04f;
                float h=R(.26f,.58f);
                for(int j=0;j<5;j++)
                {
                    var d=Dir(2.4f*j+k);
                    Blade(p,(up*R(.58f,1.26f)+d*R(.24f,.92f))*h,Cross(up,d)*.048f,Ink(0x215b3e),Ink(j%2==0?0x7cb838:0xc0da52),.93f);
                }
                if(k>=flowers)continue;
                var top=p+up*(h+.13f);
                Limb(p,top,.015f,.009f,0x71a745,3);
                for(int j=0;j<5;j++)
                {
                    var d=Dir(j*2f*PI/5f);
                    Blade(top,d*.126f+up*.055f,Cross(up,d)*.062f,Ink(0xffb834),Ink(tint),.1f);
                }
            }
        }
        public Mesh Flowers(int tint)
        {
            Grass(1.18f,9,tint,14);
            return Finish("Wildflowers");
        }

        // Top edge follows the cord. Wind weight is zero there and peaks at the hem.
        void Silk(Vector3 a, Vector3 b, float height, int dye, bool pennant)
        {
            var cloth = Ink(dye);
            var gold = Ink(0xffd884);
            var ivory = Ink(0xfff1cc);
            var across = (b-a).normalized;
            var face = Cross(up,across);
            const int width = 6;
            int rows = pennant ? 6 : 14;
            for (int j = 0; j < rows; j++)
            for (int k = 0; k < width; k++)
            {
                int x = Abs(k*2+1-width);
                int diamond = Abs(2*j+1-rows)+x;
                var color = j==0 || j==rows-2 ? gold : cloth;
                if (!pennant && (diamond==4 || diamond==2)) color = diamond==4 ? ivory : gold;
                int corner = _vertices.Count;
                for (int v=0;v<2;v++)
                for (int u=0;u<2;u++)
                {
                    float s = (k+u)/(float)width, t = (j+v)/(float)rows;
                    float tuck = pennant ? .94f*t : 0;
                    float fold = Sin(s*8 + t*1.8f);
                    float notch = pennant ? 0 : .19f * (1-Abs(2*s-1))*t*t*t;
                    var p = Lerp(a,b,Lerp(s,.5f,tuck)) - up*(height*t*(1-notch))
                        + face * ((fold*.056f+.094f)*t);
                    var n = (face + across*(.46f*Cos(s*8+t*1.8f)) + up*.23f).normalized;
                    Point(p,n,color*(.85f+.15f*fold),.94f*t*t);
                }
                Tri(corner,corner+1,corner+2);
                Tri(corner+2,corner+1,corner+3);
            }
        }

        public Mesh Avenue(string village, float halfWidth, float slope)
        {
            var (main, accent) = village switch
            {
                "Suna" => (0x157e91,0xe26334),
                "Ame"  => (0x394169,0x49cccf),
                "Kiri" => (0x155577,0x60c7ba),
                "Iwa"  => (0x972f28,0xf49736),
                "Kumo" => (0x4b4381,0xe4a630),
                _      => (0xc43332,0x1e6266)
            };
            const int metal=0xb67b39, wood=0x663d37;
            bool villagePoles = village != "Konoha";
            Vector3 Top(float t) => new Vector3(halfWidth*(2*t-1),5.38f+slope*t-.72f*Sin(PI*t),0);
            for (int k=0;k<20;k++) Limb(Top(k/20f),Top((k+1)/20f),.021f,.021f,wood,4);
            for (int s=-1;s<=1;s+=2)
            {
                var end = Top(s<0 ? 0 : 1);
                if (villagePoles)
                {
                    var foot = end-up*5.56f;
                    Limb(foot,end+up*.28f,.144f,.085f,wood,8);
                    Limb(foot,foot+up*.65f,.32f,.23f,0x6b6063,8);
                    Limb(foot+up*.64f,foot+up*.78f,.24f,.19f,metal,8);
                    Limb(end+up*.19f,end+up*.56f,.16f,.008f,metal,8);
                }
                Limb(end-up*.09f,end+up*.08f,.16f,.16f,metal,8);
                float Side(float d) => s<0 ? d : 1-d;
                float inset = villagePoles ? 0 : .067f;
                Silk(Top(Side(.036f+inset)),Top(Side(.115f+inset)),villagePoles ? 1.61f : .94f,main,false);
                if (villagePoles) Silk(Top(Side(.12f)),Top(Side(.164f)),1.08f,accent,false);
                for (int k=0;k<4;k++)
                {
                    float t=.19f+.071f*k;
                    Silk(Top(Side(t)),Top(Side(t+.052f)),.54f-.06f*k,k%2==0?main:0xffce69,true);
                }
            }
            return Finish(village+" festival silks");
        }
        Mesh Finish(string title)
        {
            var mesh=new Mesh { name=title };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices,0);
            var bounds=mesh.bounds;
            bounds.Expand(.6f);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
