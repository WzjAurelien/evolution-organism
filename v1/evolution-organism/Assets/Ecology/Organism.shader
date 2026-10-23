Shader "Ecology/Organism"
{
    Properties
    {
        _BaseColor("Inherited skin",Color)=(.4,.85,.65,1)
        _Smoothness("Smoothness",Range(0,1))=.34
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;half _Smoothness;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;};
            V Vert(A v){V o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);o.uv=v.uv;o.fog=ComputeFogFactor(o.positionCS.z);return o;}
            half4 Frag(V i):SV_Target
            {
                half3 n=normalize(i.normalWS),view=GetWorldSpaceNormalizeViewDir(i.positionWS);Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                // Subtle anatomical mottling follows the mesh UVs, so it never swims as an animal moves.
                half bands=sin(i.uv.y*42+sin(i.uv.x*18)*1.4);
                half marking=smoothstep(.42,.85,bands)*.12;
                half3 skin=_BaseColor.rgb*(1-marking);
                half diffuse=saturate(dot(n,sun.direction));
                half3 lighting=SampleSH(n)+sun.color*diffuse*sun.shadowAttenuation;
                half spec=pow(saturate(dot(n,normalize(sun.direction+view))),lerp(12,64,_Smoothness))*(.06+.14*_Smoothness)*sun.shadowAttenuation;
                half rim=pow(1-saturate(dot(n,view)),3)*.07;
                return half4(MixFog(skin*lighting+sun.color*spec+skin*rim,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
