using System;
using UnityEngine;
namespace Ecology
{
    // Planar pan, unrestricted azimuth, protected elevation. Independent of Unity input for replay tests.
    public sealed class ObservationCamera
    {
        public Vector3 focus;
        public float yaw=35,pitch=50,zoom=90;
        public bool following;
        public float panSensitivity=1;
        public void Rotate(Vector2 delta){yaw=Mathf.Repeat(yaw+delta.x*.25f,360);pitch=Mathf.Clamp(pitch-delta.y*.22f,8,88);}
        public void Zoom(float wheel){if(wheel!=0)zoom=Mathf.Clamp(zoom*Mathf.Exp(-Mathf.Sign(wheel)*Mathf.Min(1,Mathf.Abs(wheel)/3)*.22f),.8f,1000);}
        public void Release(){following=false;zoom=Mathf.Clamp(zoom*1.3f,.8f,1000);pitch=Mathf.Min(88,pitch+6);}
        public void Pan(Vector2 delta,float screenHeight)
        {
            if(following)Release();float angle=yaw*Mathf.Deg2Rad;
            Vector3 right=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 forward=new Vector3(-Mathf.Sin(angle),0,Mathf.Cos(angle));
            focus-=(right*delta.x+forward*delta.y)*(Mathf.Max(.8f,zoom)*12*panSensitivity/Mathf.Max(1,screenHeight));
            focus.x=Mathf.Clamp(focus.x,-Simulation.WorldExtent,Simulation.WorldExtent);focus.z=Mathf.Clamp(focus.z,-Simulation.WorldExtent,Simulation.WorldExtent);
        }
        public void Translate(Vector2 direction,float dt)
        {
            float a=yaw*Mathf.Deg2Rad;var right=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var forward=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a));
            focus+=(right*direction.x+forward*direction.y).normalized*Mathf.Max(3,zoom*1.2f)*panSensitivity*Mathf.Min(dt,.1f);
            focus.x=Mathf.Clamp(focus.x,-Simulation.WorldExtent,Simulation.WorldExtent);focus.z=Mathf.Clamp(focus.z,-Simulation.WorldExtent,Simulation.WorldExtent);
        }
        public Vector3 Position(Func<Vector2,float> height)
        {
            float y=yaw*Mathf.Deg2Rad,p=pitch*Mathf.Deg2Rad;
            float distance=Mathf.Max(12,zoom*2/Mathf.Max(.15f,Mathf.Sin(p)));
            Vector3 pos=focus+new Vector3(Mathf.Sin(y)*Mathf.Cos(p),Mathf.Sin(p),-Mathf.Cos(y)*Mathf.Cos(p))*distance;
            pos.y=Mathf.Max(pos.y,Mathf.Max(0,height(new Vector2(pos.x,pos.z)))+2);return pos;
        }
    }
}
