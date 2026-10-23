Shader "Ecology/Habitat"
{
    Properties { _BaseColor("Tint", Color)=(1,1,1,1) [HideInInspector] _GrazingSurface("Ground cover",Float)=0 [HideInInspector] _EcologyGrassCoverage("Actual grass cover",2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _GrazingSurface;
            CBUFFER_END
            TEXTURE2D(_EcologyGrassCoverage);SAMPLER(sampler_EcologyGrassCoverage);
            struct A { float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2; };
            V Vert(A v){V o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);o.color=v.color;o.fog=ComputeFogFactor(o.positionCS.z);return o;}
            half4 Frag(V i, bool frontFace:SV_IsFrontFace):SV_Target
            {
                half3 n=normalize(i.normalWS)*(frontFace?1:-1);Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 lighting=SampleSH(n)+sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                half detail=sin(i.positionWS.x*2.6+sin(i.positionWS.z*.7))*sin(i.positionWS.z*2.2)*.025;
                half3 surface=i.color.rgb*_BaseColor.rgb;
                if(_GrazingSurface>.5){
                    float cover=SAMPLE_TEXTURE2D(_EcologyGrassCoverage,sampler_EcologyGrassCoverage,saturate((i.positionWS.xz+512)/1024)).r;
                    float2 grain=i.positionWS.xz*6,cell=floor(grain),blend=frac(grain);blend=blend*blend*(3-2*blend);
                    float4 hashes=frac(sin(float4(dot(cell,float2(127.1,311.7)),dot(cell+float2(1,0),float2(127.1,311.7)),dot(cell+float2(0,1),float2(127.1,311.7)),dot(cell+1,float2(127.1,311.7))))*43758.5453);
                    float noise=lerp(lerp(hashes.x,hashes.y,blend.x),lerp(hashes.z,hashes.w,blend.x),blend.y);
                    float threshold=lerp(.12,.88,noise),alive=smoothstep(threshold-.1,threshold+.1,cover);
                    float meadow=smoothstep(.4,1.5,i.positionWS.y)*(1-smoothstep(7,13,i.positionWS.y))*smoothstep(.45,.8,n.y);
                    half3 soil=lerp(half3(.065,.043,.024),half3(.16,.11,.065),noise);
                    surface=lerp(surface,soil,meadow*(1-alive));
                }
                return half4(MixFog(surface*lighting*(1+detail),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
