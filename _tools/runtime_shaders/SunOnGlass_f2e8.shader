// Runtime ShaderLab from game code (no compiled asset exists): SunOnGlass.Initialize, src/Game/Assembly-CSharp/SunOnGlass.cs:35
//   "Shader \"f2e8\" {Properties {_MainTex (\"Base\", 2D) = \"white\" {}}SubShader {Tags {\"Queue\" = \"Transparent\" } Fog { Mode Off }
//    ZWrite Off  Blend One One Pass { SetTexture [_MainTex] {constantColor (SunColor*1.3, 0)  combine constant * texture}}}} "
// Laid out like the exported shaders (SubShader-level state moved into the pass, same ShaderLab meaning). The constantColor
// literal is built from SunColor at run time: it is the property _CWConstant here, set by the shim from the string's numbers.
Shader "f2e8" {
Properties {
 _MainTex ("Base", 2D) = "white" { }
 _CWConstant ("constantColor (runtime literal)", Color) = (1,1,1,0)
}
SubShader {
 Tags { "QUEUE"="Transparent" }
 Pass {
  Tags { "QUEUE"="Transparent" }
  ZWrite Off
  Fog { Mode Off }
  Blend One One
  SetTexture [_MainTex] { ConstantColor [_CWConstant] combine constant * texture }
 }
}
}
