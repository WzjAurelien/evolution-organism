Shader "Ecology/Water"
{
    Properties {_BaseColor("Water",Color)=(.12,.36,.41,1)}
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half fog:TEXCOORD1;};
            V Vert(A v){V o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
            half4 Frag(V i):SV_Target
            {
                float2 p=i.positionWS.xz;float t=_Time.y;
                half3 n=normalize(half3(cos(p.x*.8+p.y*.24+t*.5)*.045,1,sin(p.y*.65-p.x*.17+t*.38)*.06));
                half3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);Light sun=GetMainLight();
                half fresnel=pow(1-saturate(dot(n,view)),4),glint=pow(saturate(dot(n,normalize(view+sun.direction))),90)*.5;
                half shimmer=sin(p.x*1.3+p.y*.47+t*.35)*sin(p.y*.9+t*.24)*.025;
                half3 color=lerp(_BaseColor.rgb*(.8+shimmer),half3(.39,.57,.61),fresnel*.7)+sun.color*glint;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
