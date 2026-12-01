// Unity built-in shader source. Copyright (c) 2016 Unity Technologies. MIT license (see license.txt)
// from https://github.com/TwoTailsGames/Unity-Built-in-Shaders/blob/master/DefaultResourcesExtra/VR/Shaders/SpatialMappingWireframe.shader
// This is adjusted version, allowing to tweak color of Wireframe, make it barely visible (alpha of color).
// Allows for a texture.
Shader "Custom/PreviewWithWireframe (Unlit Texture)"
{
    Properties 
    {
        [Header(Wireframe)]
        _WireThickness ("Wire Thickness", RANGE(0, 800)) = 100
        _WireColor("Wireframe Color", Color) = (1,1,1,1)
    } 

    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Cull Off

        Pass
        {
            // Wireframe shader based on the the following
            // http://developer.download.nvidia.com/SDK/10/direct3d/Source/SolidWireframe/Doc/SolidWireframe.pdf

            CGPROGRAM
            #pragma target 3.5
            #pragma require geometry
            #pragma require setrtarrayindexfromanyshader //so that the 'SV_RenderTargetArrayIndex' works

            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag

            #pragma multi_compile  _  SAMPLER_POINT //Point-filtering (for pixelated look), else Bilinear
            #pragma multi_compile  NUM_SLICES_UPTO_8  NUM_SLICES_UPTO_16  NUM_SLICES_UPTO_24
          
            #define USING_TEXTURE_ARRAY  //for the  DECLARE_TEXTURE2D_OR_ARRAY.  define because Always using texture arrays

            #include "UnityCG.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/TextureArrays_AutoDefines.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/UDIM_AutoDefines.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/SpvUvInspectBrushSpace.cginc"


            DECLARE_TEXTURE2D_OR_ARRAY(_MainTex) //depending on  'multi_compile USING_TEXTURE_ARRAY'
            float _WireThickness;
            fixed4 _WireColor;

            #ifdef SAMPLER_POINT
              SamplerState sampler_PointClamp;
            #else
              SamplerState sampler_LinearClamp;
            #endif

            // Warp / inspect navigate uniforms live in SpvUvInspectBrushSpace.cginc (shared with the brush).

            struct appdata{
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            }; 

            struct v2g{
                float4 projectionSpaceVertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            }; 

            struct g2f{
                float4 projectionSpaceVertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 dist : TEXCOORD1;
                float sliceIx : TEXCOORD2;
                uint renderIx : SV_RenderTargetArrayIndex;
            };


            //func
            v2g vert (appdata v){
                v2g o;
                o.projectionSpaceVertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }



            float4 get_uv_pos(float2 uv) {
                return SpvUvInspectLayoutClipPos(uv);
            }


            //func
            [maxvertexcount(3)]
            void geom(triangle v2g IN[3], inout TriangleStream<g2f> triangleStream)
            {
                uint renderIx = max(0, uv_to_renderTargIX(IN[0].uv)); //determine UDIM sector, before doing loopUV(uv).

                float2 rawUv[3];
                float2 loopedUv[3];
                float2 p[3];
                for(int i=0; i<3; ++i){
                    rawUv[i] = IN[i].uv;
                    // Sample the slice in [0,1]. Layout clip still uses raw UDIM UV so islands sit on
                    // 1002/1003 in UV Edit. Raw 1.x into Clamp read empty on extra tiles.
                    loopedUv[i] = loopUV(rawUv[i]);
                    p[i] = IN[i].projectionSpaceVertex.xy / IN[i].projectionSpaceVertex.w;
                }
                float2 edge[3] =  { p[2]-p[1],  p[2]-p[0],  p[1]-p[0] };

                // To find the distance to the opposite edge, we take the
                // formula for finding the area of a triangle Area = Base/2 * Height,
                // and solve for the Height = (Area * 2)/Base.
                // We can get the area of a triangle by taking its cross product
                // divided by 2.  However we can avoid dividing our area/base by 2
                // since our cross product will already be double our area.
                float area = abs(edge[1].x * edge[2].y - edge[1].y * edge[2].x);
                float wireThickness = 800 - _WireThickness;

                g2f o;
                //first vertex:
                float4 uv_pos = get_uv_pos(rawUv[0]);
                o.projectionSpaceVertex = lerp(IN[0].projectionSpaceVertex, uv_pos, _GLOBAL_WarpIntoUVSpace01);

                o.dist.xyz = float3( (area / length(edge[0])), 0.0, 0.0) * o.projectionSpaceVertex.w * wireThickness;
                o.dist.w = 1.0 / o.projectionSpaceVertex.w;
                o.uv = loopedUv[0];
                o.sliceIx = renderIx;
                o.renderIx = _GLOBAL_WarpIntoUVSpace01 > 0.5 ? 0 : renderIx;
                triangleStream.Append(o);

                //second vertex:
                uv_pos = get_uv_pos(rawUv[1]);
                o.projectionSpaceVertex = lerp(IN[1].projectionSpaceVertex, uv_pos, _GLOBAL_WarpIntoUVSpace01);

                o.dist.xyz = float3(0.0, (area / length(edge[1])), 0.0) * o.projectionSpaceVertex.w * wireThickness;
                o.dist.w = 1.0 / o.projectionSpaceVertex.w;
                o.uv = loopedUv[1];
                o.sliceIx = renderIx;
                o.renderIx = _GLOBAL_WarpIntoUVSpace01 > 0.5 ? 0 : renderIx;
                triangleStream.Append(o);

                //third vertex:
                uv_pos = get_uv_pos(rawUv[2]);
                o.projectionSpaceVertex = lerp(IN[2].projectionSpaceVertex, uv_pos, _GLOBAL_WarpIntoUVSpace01);

                o.dist.xyz = float3(0.0, 0.0, (area / length(edge[2]))) * o.projectionSpaceVertex.w * wireThickness;
                o.dist.w = 1.0 / o.projectionSpaceVertex.w;
                o.uv = loopedUv[2];
                o.sliceIx = renderIx;
                o.renderIx = _GLOBAL_WarpIntoUVSpace01 > 0.5 ? 0 : renderIx;
                triangleStream.Append(o);
                triangleStream.RestartStrip();
            }



            fixed4 frag (g2f i) : SV_Target{
                float minDistanceToEdge = min(i.dist[0], min(i.dist[1], i.dist[2])) * i.dist[3];

                #ifdef SAMPLER_POINT 
                  float4 texCol =   SAMPLE_TEXTURE2D_OR_ARRAY_SAMPLER(_MainTex, float3(i.uv.xy, i.sliceIx), _PointClamp);
                #else
                  float4 texCol =   SAMPLE_TEXTURE2D_OR_ARRAY_SAMPLER(_MainTex, float3(i.uv.xy, i.sliceIx), _LinearClamp);
                #endif

                // Smooth our line out 
                float t = exp2(-2 * minDistanceToEdge * minDistanceToEdge); 
                      t *= _WireColor.a;

                fixed4 finalColor = lerp(texCol, _WireColor, t);
                finalColor.a = 1; 

                return finalColor; 
            }
            ENDCG
        }
    }
} 