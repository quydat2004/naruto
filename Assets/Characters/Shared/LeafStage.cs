using UnityEngine;
using UnityEngine.Rendering;

namespace LeafVillage
{
    [DefaultExecutionOrder(-100)]
    public sealed class LeafStage : MonoBehaviour
    {
        public LeafActor[] team;
        public Camera lens;
        public RenderPipelineAsset pipeline;
        public Vector3[] origins;
        public int selected;
        public bool groupView;
        public bool automaticCamera=true;
        RenderPipelineAsset previous;
        string last;
        float clock,locked;
        bool hasPipeline;
        Vector3 defaultCamera;
        Quaternion defaultRotation;
        public LeafActor Current => team[Mathf.Clamp(selected,0,team.Length-1)];
        void OnEnable() {
            if(pipeline && GraphicsSettings.currentRenderPipeline!=pipeline){
                previous=QualitySettings.renderPipeline;QualitySettings.renderPipeline=pipeline;hasPipeline=true;
            }
            if(lens){defaultCamera=lens.transform.position;defaultRotation=lens.transform.rotation;}
        }
        void OnDisable(){if(hasPipeline&&QualitySettings.renderPipeline==pipeline)QualitySettings.renderPipeline=previous;hasPipeline=false;}
        static float Ground(Vector3 x) {
            if(Physics.Raycast(x+Vector3.up*4,Vector3.down,out RaycastHit h,10,1<<0,QueryTriggerInteraction.Ignore))return h.point.y+.005f;
            return x.y;
        }
        public void ResetHomes() {
            for(int i=0;i<team.Length;i++) {
                var p=origins[i];p.y=Ground(p);team[i].transform.SetPositionAndRotation(p,Quaternion.identity);team[i].Play("Idle");
            }
            locked=0;clock=0;last="Idle";
        }
        public void Trigger(string action,float duration) {clock=0;locked=duration;last=action;Current.Play(action,.05f);}
        public void Tick(float dt,Vector3 motion,bool sprint) {
            LeafActor a=Current;clock+=dt;
            if(locked>0 && clock>=locked){locked=0;last="";clock=0;}
            Vector3 p=a.transform.position;
            if(locked<=0) {
                string state=motion.sqrMagnitude>.01f?(sprint?"Run":"Walk"):"Idle";
                if(last!=state){a.Play(state);last=state;}
                if(motion.sqrMagnitude>.01f){
                    a.transform.rotation=Quaternion.LookRotation(motion.normalized);
                    p+=motion.normalized*(sprint?5.36f:1.85f)*dt;
                }
            } else if(last=="Dash")p+=a.transform.forward*7.8f*dt;
            float lift=0;
            if(locked>0&&last=="Jump"){
                float u=clock/locked;
                p+=motion.normalized*dt*3.2f;
                lift=1.25f*Mathf.Sin(Mathf.PI*u);
                if(u>.76f && a.action!="Land")a.Play("Land");
                else if(u>.46f && u<=.76f && a.action!="Fall")a.Play("Fall");
            }
            if((new Vector2(p.x-origins[selected].x,p.z-origins[selected].z)).magnitude>11.5f)p=origins[selected];
            p.y=origins[selected].y;p.y=Ground(p)+lift;a.transform.position=p;
            if(automaticCamera&&!groupView){
                bool tall=a.hero=="Jiraiya"&&a.action=="Special";
                var center=p+Vector3.up*a.height*(tall?.601f:.503f);
                var cam=center+new Vector3(1.31f,.36f,3.44f)*(tall?1.256f:1f);
                lens.transform.position=Vector3.Lerp(lens.transform.position,cam,Mathf.Clamp01(dt*9));
                lens.transform.LookAt(center);
            }
        }
        void Update(){
            if(team==null||team.Length==0)return;
            var v=Current;
            if(Input.GetKeyDown(KeyCode.Tab)){ResetHomes();selected=(selected+1)%team.Length;groupView=false;}
            if(Input.GetKeyDown(KeyCode.R)){ResetHomes();groupView=team.Length>1;lens.transform.SetPositionAndRotation(defaultCamera,defaultRotation);}
            if(Input.GetKeyDown(KeyCode.V))v.ChangeCostume((v.costume+1)%v.costumes.Length);
            if(Input.GetKeyDown(KeyCode.Space))Trigger("Jump",1.16f);
            if(Input.GetKeyDown(KeyCode.Q))Trigger("Dash",.52f);
            if(Input.GetKeyDown(KeyCode.E))Trigger("Special",1.31f);
            if(Input.GetKeyDown(KeyCode.F))Trigger("Attack",.73f);
            if(Input.GetKeyDown(KeyCode.C))Trigger("Climb",1.17f);
            if(Input.GetKeyDown(KeyCode.B))Trigger("Swim",1.35f);
            if(Input.GetKeyDown(KeyCode.H))Trigger("Hit",.48f);
            if(Input.GetKeyDown(KeyCode.N))Trigger("Knockdown",2);
            v.smile=Input.GetKey(KeyCode.Alpha1)?1:0;v.anger=Input.GetKey(KeyCode.Alpha2)?1:0;
            v.surprise=Input.GetKey(KeyCode.Alpha3)?1:0;v.speech=Input.GetKey(KeyCode.Alpha4)?Mathf.Abs(Mathf.Sin(Time.time*10)):0;
            v.gazeHorizontal=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);
            v.gazeVertical=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
            Vector3 direction=new Vector3((Input.GetKey(KeyCode.A)?1:0)-(Input.GetKey(KeyCode.D)?1:0),0,(Input.GetKey(KeyCode.S)?1:0)-(Input.GetKey(KeyCode.W)?1:0));
            if(direction.sqrMagnitude>.01f||locked>0)groupView=false;
            Tick(Time.deltaTime,direction,Input.GetKey(KeyCode.LeftShift));
        }
    }
}