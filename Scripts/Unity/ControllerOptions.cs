using System;
using UnityEngine;
namespace SilentHillPort.Unity
{
    internal static class ControllerOptions
    {
        internal static void Draw(Rect r, Func<Rect,string,bool> button, GUIStyle label)
        {
            float row=r.height/6f;
            Rect R(int i)=>new Rect(r.x,r.y+i*row,r.width,row-3);
            if(button(R(0),"Controller Input: "+PCGamepadInput.ModeName))PCGamepadInput.CycleMode();
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&PCGamepadInput.Mode!=1;
            if(button(R(1),"Button Icons: "+PCGamepadInput.IconName))PCGamepadInput.CycleIcons();
            if(button(R(2),"Button Prompt Style: "+ControllerPromptAssets.StyleName))ControllerPromptAssets.CycleStyle();
            float speed=PCGamepadInput.Sensitivity;
            float next=OptionsWidgets.Slider(R(3),"Cursor Speed "+Mathf.RoundToInt(speed*100)+"%",speed,.25f,2,label);
            if(!Mathf.Approximately(speed,next))PCGamepadInput.SetSpeed(next);
            float deadzone=PCGamepadInput.Deadzone;
            next=OptionsWidgets.Slider(R(4),"Deadzone "+Mathf.RoundToInt(deadzone*100)+"%",deadzone,.05f,.4f,label);
            if(!Mathf.Approximately(deadzone,next))PCGamepadInput.SetDeadzone(next);
            GUI.enabled=enabled;
            GUI.Label(R(5),!PCGamepadInput.BackendAvailable?"Install Input System; set Active Input Handling to Both.":PCGamepadInput.Connected?"Gamepad connected":"No gamepad connected",label);
        }
    }
}
