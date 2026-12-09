Shader "Inhumanity/Voxel Character"
{
    Properties
    {
        _MainTex ("Surface Texture", 2D) = "white" {}
        _Color ("Surface Tint", Color) = (1,1,1,1)
        _Infected ("Infection", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 180
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0
        half _Infected;
        sampler2D _MainTex;
        float4 _MainTex_ST;
        fixed4 _Color;
        struct Input
        {
            float2 tiles;
            float4 tint;
        };
        void vert(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input,output);
            output.tiles=vertex.texcoord.xy;
            output.tint=vertex.color;
        }
        void surf(Input input, inout SurfaceOutput output)
        {
            float2 texel=floor(input.tiles*13);
            float grit=frac(sin(dot(texel,float2(19.17,71.32)))*43758.5453);
            half exposed=1-step(.10,abs(input.tint.a-.45));
            half iris=1-step(.09,abs(input.tint.a-.74));
            half3 color=input.tint.rgb;
            half luma=dot(color,half3(.22,.71,.07));
            half3 sick=half3(.38,.49,.31)+luma*.19;
            color=lerp(color,sick,exposed*_Infected);
            color=lerp(color,half3(.35,.16,.14),exposed*_Infected*step(.965,grit)*.68);
            color=lerp(color,half3(.61,.92,.19),iris*_Infected);
            fixed3 surface = tex2D(_MainTex,input.tiles*_MainTex_ST.xy+_MainTex_ST.zw).rgb;
            output.Albedo=color*surface*_Color.rgb*(.91+.13*grit);
            output.Emission=half3(.38,.62,.075)*iris*_Infected;
            output.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}

