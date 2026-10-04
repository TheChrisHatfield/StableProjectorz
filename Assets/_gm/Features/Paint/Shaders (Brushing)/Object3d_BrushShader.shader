//for painting a 2d mask that wraps around a 3d object.
//We drag mouse on the screen, and the object texture gets modified (mask texture gets).
//We are painting a very cheap R8 texture, so fragment function will return 'float', not 'float4'.
//
//NOTICE: there exists 'Object3d_BrushShader_NoConservativeRaster' which you must update too if changing this shader.
// Check its own comment.

Shader "Custom/Object3d_BrushShader"{
    Properties{
        _ScreenAspectRatio("Screen Aspect Ratio", Float) = 1

        //DON'T remove. Helps us to ensure it's zero when not provided from c#.
        _ExtraVisibility("ExtraVisibility", Float) = 0 

        [Header(Brush Properties)]
        _BrushStamp ("Brush Texture (circular gradient, etc)", 2D) = "white" {}
        _BrushStampStronger("BrushStampStronger", Float) = 0.0
        _BrushStrength ("Brush Strength [-1,1] (x:prev, y:new, zw:0)", Vector) = (1,1,0,0)
        _PrevNewBrushScreenCoord ("Stroke Coordinates (prev, new)", Vector) = (0,0,0,0)
        _BrushSize_andFirstFrameFlag("BrushSize (prev, new, isFirstFrame, 0)", Vector) = (1,1,0,0)
        _BrushAngleRad("Brush angle (radians)", Float) = 0
        _BrushRoundness01("Brush roundness 0-1", Float) = 1
        _SymmetryMode("Symmetry: 0 off, 1 screen, 2 mesh, 3 object mirror", Float) = 0
        _MirrorPrevNewBrushScreenCoord("Mesh mirror stroke (prev.xy, new.zw)", Vector) = (0,0,0,0)
        _SymmetryPlanePointWS("Symmetry plane point (world, mode 3)", Vector) = (0,0,0,0)
        _SymmetryPlaneNormalWS("Symmetry plane normal (world, mode 3)", Vector) = (1,0,0,0)
    }
    SubShader{
        Tags { "RenderType"="Opaque" } 
        LOD 100
        Cull Off

        Conservative True // removes the seams, but doesn't work on old GPUS like AMD RX560 (GTX 1060 equivalent)
                          // It causes entire shader to malfunction, so we have exact copy of this shader without this setting. 
        Pass{             // 'Object3d_BrushShader_NoConservativeRaster'
            CGPROGRAM
            #pragma target 3.5
            #pragma require geometry
            #pragma require setrtarrayindexfromanyshader //for SV_RenderTargetArrayIndex

            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag

            #pragma multi_compile  NUM_SLICES_UPTO_8  NUM_SLICES_UPTO_16  NUM_SLICES_UPTO_24
            
            #define USING_TEXTURE_ARRAY //<---define, not using multi_compile, because always using arrays.

            #include "UnityCG.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/TextureArrays_AutoDefines.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/UDIM_AutoDefines.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/SpvUvInspectBrushSpace.cginc"


            sampler2D _LastCameraDepthTexture;

            float _ClickDepth01;      // linear01 depth at the user's click point
            float _DepthFalloffRange;  // depth range for falloff (0 = disabled)

            //uv space texture.  
            //If non-zero, a texel is visible by the projection camera.
            // R: With fade-effect applied to edges of model.
            // G: without any fade effect. True (real visibility) of texel to the projector camera. 
            //    Helps to identify front-facing reverse side of 3d models.
            DECLARE_TEXTURE_OR_ARRAY(_ProjVisibility);  
            float _ExtraVisibility;//usually zero, but if don't have visibility texture, we can set this to 1.

            // Only contains the brush-dab from previous frame. Usually looks like a "worm" on a black texture.
            // We will paste these values over some specific mask ('_CurrentBrushMask') which we are currently painting, soon.
            // Has range [0,1]
            DECLARE_TEXTURE_OR_ARRAY(_PrevBrushPathTex);
             
            float _ScreenAspectRatio;
            sampler2D _BrushStamp;
            float _BrushStampStronger;//when Erasing masks, we have to enhance the effect.
            float4 _BrushStrength;
            float4 _PrevNewBrushScreenCoord;
            float4 _BrushSize_andFirstFrameFlag; //(previous size, new size, isFirstFrame, 0)
            float _BrushAngleRad;
            float _BrushRoundness01;
            float _SymmetryMode;
            float4 _MirrorPrevNewBrushScreenCoord;
            float _SymmetryMirrorAngleDeltaRad;
            // Mode 3 (object mirror): mesh symmetry plane in world space. Each fragment's world position is
            // reflected across this plane and the ORIGINAL stroke is evaluated there — exact bilateral symmetry.
            float4 _SymmetryPlanePointWS;
            float4 _SymmetryPlaneNormalWS;

            float3 SymmetryPlaneNormalUnit(){
                float3 n = _SymmetryPlaneNormalWS.xyz;
                return dot(n, n) > 1e-8 ? normalize(n) : float3(1, 0, 0);
            }
            float3 ReflectWorldAcrossSymmetryPlane(float3 wPos, float3 nUnit){
                float d = dot(wPos - _SymmetryPlanePointWS.xyz, nUnit);
                return wPos - 2.0 * d * nUnit;
            }
            float4 _StampPosSizeStr[64]; // Splotch mode: (x, y, size, strength) per stamp. Unused when _StampCount 0.
            int _StampCount; // >0 = splotch mode; 0 = continuous segment

            float _FadeByNormal; //0 or 1.  1 will prevent brushing on surfaces that face away from camera.
                                 // We want to fade by normal when adding stuff, and disable this when erasing.

            struct VertexInput{
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;   
                float3 normal : normal;
            };

            struct GeomInput{
                float2 uv : TEXCOORD0;
                float4 objVertex : TEXCOORD1;
                float3 objNormal : TEXCOORD2;
                float3 objViewDir : TEXCOORD3;
            };

            struct PixelInput{
                float2 uv : TEXCOORD0;
                float4 fragScreenSpaceUV : TEXCOORD1;
                float4 screenPos_SV : SV_POSITION;
                uint renderIx : SV_RenderTargetArrayIndex;

                float3 worldNormal : TEXCOORD2;
                float3 worldViewDir : TEXCOORD3;

                // Mode 3 (object mirror): this fragment's world position reflected across the symmetry
                // plane, projected with the same VP matrix; plus mirrored normal / view dir for the fade.
                float4 fragScreenSpaceUV_M : TEXCOORD4;
                float3 worldNormalM : TEXCOORD5;
                float3 worldViewDirM : TEXCOORD6;
                // 1 when the triangle was kept ONLY because its mirror twin faces the camera (mode 3).
                // Such fragments must not receive a primary evaluation — the old geom cull protected the
                // reverse side from direct painting, and that protection must survive symmetry.
                float keptForMirrorOnly : TEXCOORD7;
                // Viewport screen pos (ComputeScreenPos) for this texel in UV-inspect layout — matches PreviewWithWireframe warp.
                float4 uvLayoutScreenPos : TEXCOORD8;
            };


            GeomInput vert(VertexInput i){
                GeomInput g;
                g.objVertex  = i.vertex;
                g.objNormal  = i.normal;
                g.objViewDir = ObjSpaceViewDir(i.vertex);
                g.uv =  i.uv;
                return g;
            }


            PixelInput Init_pixelInput(in GeomInput g, uint renderIx, float keptForMirrorOnly, float2 meshUvRawForLayout){
                PixelInput pix;
                
                pix.renderIx = renderIx;
                pix.keptForMirrorOnly = keptForMirrorOnly;
                pix.uvLayoutScreenPos = SpvMeshUvRawToComputeScreenPos(meshUvRawForLayout);
                g.uv = loopUV(g.uv);//so that UDIMs can sample textures like usual, in [0,1] space.
                pix.uv = g.uv;

                pix.fragScreenSpaceUV = UnityObjectToClipPos(g.objVertex); // Transform the vertex position to clip space
                pix.fragScreenSpaceUV = ComputeScreenPos(pix.fragScreenSpaceUV);

                g.uv.y =  1.0 - g.uv.y; // Invert the Y-coordinate of the UV
                float2 clipSpaceUV =  g.uv*2 - 1; // Convert UVs from [0, 1] range to [-1, 1] (clip space)
                pix.screenPos_SV =  float4(clipSpaceUV, 0, 1); // Set z to zero and w to one for correct depth

                // World-space normal/view for FadeByNormal — must match the mirror path's basis.
                // Object-space dots diverge under non-uniform scale and made symmetric twins unequal.
                float3 nUnit = SymmetryPlaneNormalUnit();
                float3 wPos  = mul(unity_ObjectToWorld, float4(g.objVertex.xyz, 1)).xyz;
                float3 wN = UnityObjectToWorldNormal(g.objNormal);
                pix.worldNormal  = wN;
                pix.worldViewDir = _WorldSpaceCameraPos.xyz - wPos;

                // Mode 3 (object mirror) data. Cheap enough to compute unconditionally; ignored unless _SymmetryMode == 3.
                float3 wPosM = ReflectWorldAcrossSymmetryPlane(wPos, nUnit);
                pix.fragScreenSpaceUV_M = ComputeScreenPos(mul(UNITY_MATRIX_VP, float4(wPosM, 1)));
                pix.worldNormalM  = wN - 2.0 * dot(wN, nUnit) * nUnit;
                pix.worldViewDirM = _WorldSpaceCameraPos.xyz - wPosM;

                return pix;
            }


            // Helps to do a manual backface cull.
            // We want to prevent current (this) projection from affecting the reverse side, and putting black color there.
            // Very useful, if users have a clone of same 3D model but rotated 180 degrees, and the back side of clone is facing us.
            // NOTICE: we can't rely on vertex normals, because polygon smoothing groups might be used, even if model is low-poly.
            [maxvertexcount(3)]
            void geom(triangle GeomInput vertices[3],  inout TriangleStream<PixelInput> triStream){
                // Calculate the normal of the triangle
                float3 edge1 = vertices[1].objVertex - vertices[0].objVertex;
                float3 edge2 = vertices[2].objVertex - vertices[0].objVertex;
                float3 normal = cross(edge1, edge2);//normalize not needed.

                float3 viewDir = vertices[0].objViewDir*0.3333333f 
                               + vertices[1].objViewDir*0.3333333f 
                               + vertices[2].objViewDir*0.3333333f;
                viewDir = viewDir;
                // Discard the triangle if it's facing away
                bool isFacingPrimary =  dot(normal, viewDir) >= 0;
                bool keptForMirrorOnly = false;
                // UV inspect draws every island. 3D backface cull would drop texels that are on screen in the atlas.
                bool paintFlattenedAtlas = _GLOBAL_WarpIntoUVSpace01 >= 0.5;
                if( !isFacingPrimary && _SymmetryMode > 2.5 && !paintFlattenedAtlas ){
                    // Object mirror: keep triangles whose plane-reflected twin faces the camera, so the
                    // mirror side still receives symmetric paint when it is angled away from the view.
                    // Marked keptForMirrorOnly: their fragments get the MIRROR evaluation only — the
                    // primary cull still protects the reverse side from direct painting.
                    float3 nUnit = SymmetryPlaneNormalUnit();
                    float3 wA = mul(unity_ObjectToWorld, float4(vertices[0].objVertex.xyz, 1)).xyz;
                    float3 wB = mul(unity_ObjectToWorld, float4(vertices[1].objVertex.xyz, 1)).xyz;
                    float3 wC = mul(unity_ObjectToWorld, float4(vertices[2].objVertex.xyz, 1)).xyz;
                    float3 wFaceN = cross(wB - wA, wC - wA);
                    float3 wFaceNM = wFaceN - 2.0 * dot(wFaceN, nUnit) * nUnit; // mirrored outward normal
                    float3 centroidM = ReflectWorldAcrossSymmetryPlane((wA + wB + wC) / 3.0, nUnit);
                    keptForMirrorOnly = dot(wFaceNM, _WorldSpaceCameraPos.xyz - centroidM) >= 0;
                }
                if( !paintFlattenedAtlas && !isFacingPrimary && !keptForMirrorOnly ){ return; }

                uint renderIx = max(0, uv_to_renderTargIX(vertices[0].uv));

                for (int i=0; i<3; i++){
                    PixelInput pix = Init_pixelInput(vertices[i], renderIx, keptForMirrorOnly ? 1.0 : 0.0, vertices[i].uv);
                    triStream.Append(pix);
                }
            } 


            #include "Assets/_gm/_Core/Shader_Includes/BrushEffects.cginc"
            #include "Assets/_gm/_Core/Shader_Includes/ShaderEffects.cginc"
             
            //checks if Projector Camera sees this texel.
            //Otherwise we will ignore any brush operations, if our current camera can observe the texel.
            float isVisibleToProjCamera(float3 objUV_withSlice){
                //0 if not visible to its projectorCamera, else visible:
                float projVsibil = SAMPLE_TEXTURE_OR_ARRAY(_ProjVisibility, objUV_withSlice).g;
                      projVsibil += _ExtraVisibility;
                return projVsibil > 0;
            }



            float2 SpvBrushTestScreenPos(PixelInput i){
                // frag() already divided xyz by w. Dividing again sends every SD stamp off the cursor.
                float2 screen3d = i.fragScreenSpaceUV.xy;
                float2 screenUv = i.uvLayoutScreenPos.xy / max(i.uvLayoutScreenPos.w, 1e-6);
                return lerp(screen3d, screenUv, saturate(_GLOBAL_WarpIntoUVSpace01));
            }

            float frag (PixelInput i) : SV_Target{
                i.fragScreenSpaceUV.xyz /= i.fragScreenSpaceUV.w;
                float2 brushTestScreen = SpvBrushTestScreenPos(i);

                float3 uv_withSliceIx =  float3(i.uv.xy, i.renderIx);

                // Only allow painting the texels that are visible to the projector camera.
                // This is important, to prevent user from "painting" on the reverse side of projection.
                // Projection would still be invisible back there, but it would cause all other projections 
                // to become invisible there too. (due to Equalization of mask weights)
                float isVis     = isVisibleToProjCamera(uv_withSliceIx);
                
                //prevent painting on surfaces that are behind the camera:
                float isInFront = 1.0;
                if (_GLOBAL_WarpIntoUVSpace01 < 0.999) {
                    isInFront = isOutsideScreen_or_behind(i.fragScreenSpaceUV) ? 0 : 1;
                }

                // notice, '0.001f' was causing painting-through the belt of leather bag.
                // It depends on Near & Far clip planes. [0.25, 1000] needs 0.00003 (three-hundred-thousandth), it's a good value.
                // I tested it on objects of different import-scale factors (0.0001 to 1000 ratio), 
                // that were then resized into a 3x3x3 bounding box.  It also works well with projection-shader.
                // NOTICE: brining far plane closer WILL WORSEN THE QUALITY. Depth is non-linearly distributed.
                // BY BRINING FAR-PLANE CLOSER, YOU ARE SHIFTING LOW PRECISION CLOSER TO THE OBJECT. Default far plane is 1000 and is good.
                //
                // NOTICE: it's also affected by directional light. 
                // It must exist in the scene (WITH SHADOWS ENABLED), else camera depth will be severely degraded by unity.
                float depthOffset = 0.00003;
                float notObscured = 1.0;
                float depthFalloff = 1.0;
                if (_GLOBAL_WarpIntoUVSpace01 < 0.999) {
                    float depth   = Linear01Depth(tex2D(_LastCameraDepthTexture, i.fragScreenSpaceUV).r);// Sample the depth texture.
                    float myDepth = Linear01Depth(i.fragScreenSpaceUV.z) - depthOffset;
                    notObscured = myDepth <= depth ?  1 : 0;
                    if (_DepthFalloffRange > 0.0001 && _ClickDepth01 > 0.0001) {
                        float depthDist = abs(myDepth - _ClickDepth01);
                        depthFalloff = saturate(1.0 - depthDist / _DepthFalloffRange);
                    }
                }

                float gateP = isVis * isInFront * notObscured * depthFalloff;
                // Triangle survived the cull only for its mirror twin: no direct painting on it.
                gateP *= i.keptForMirrorOnly > 0.5 ? 0.0 : 1.0;

                // Mode 3 (object mirror): the same gates evaluated at this fragment's plane-reflected
                // position, so a mirror-side texel paints exactly when/where its geometric twin would.
                float gateM = 0.0;
                float2 mirrorUV = i.fragScreenSpaceUV.xy;
                float normalDotViewM = 1.0;
                // Full UV layout stores the brush in atlas screen space. Mode 3's mirror UV is a 3D
                // projection of the reflected world point, so testing it here stamps the wrong island.
                if (_SymmetryMode > 2.5 && _GLOBAL_WarpIntoUVSpace01 < 0.999) {
                    float4 uvM = i.fragScreenSpaceUV_M;
                    // Reflected point can land behind the camera (w<=0). Dividing then aliases UV/depth
                    // back into valid range and can open gateM on the wrong surface — same class of bug
                    // as the MultiProjection cursor phantom ring.
                    if (uvM.w > 0.0) {
                        uvM.xyz /= uvM.w;
                        mirrorUV = uvM.xy;
                        float isInFrontM = isOutsideScreen_or_behind(uvM) ? 0 : 1;
                        float depthM   = Linear01Depth(tex2Dlod(_LastCameraDepthTexture, float4(uvM.xy, 0, 0)).r);
                        float myDepthM = Linear01Depth(uvM.z) - depthOffset;
                        float notObscuredM = myDepthM <= depthM ? 1 : 0;
                        float depthFalloffM = 1.0;
                        if (_DepthFalloffRange > 0.0001 && _ClickDepth01 > 0.0001) {
                            depthFalloffM = saturate(1.0 - abs(myDepthM - _ClickDepth01) / _DepthFalloffRange);
                        }
                        gateM = isVis * isInFrontM * notObscuredM * depthFalloffM;
                        normalDotViewM = _FadeByNormal==0 ? 1 : dot(normalize(i.worldNormalM), normalize(i.worldViewDirM));
                    }
                }

                // Not visible. NOTICE, discard, - don't optimize it!!
                // Useful when there is a clone version of objects (allows users to bake two sides at once)
                if(gateP <= 0 && gateM <= 0){ discard; }

                PaintInBrushStroke_Input pibs_input;
                pibs_input.screenAspectRatio  = _ScreenAspectRatio;
                pibs_input.fragScreenSpaceUV  = brushTestScreen;
                pibs_input.PrevNewBrushScreenCoord      = _PrevNewBrushScreenCoord;
                pibs_input.BrushSizes_andFirstFrameFlag = _BrushSize_andFirstFrameFlag;
                pibs_input.BrushStrength01 = abs(_BrushStrength.xy);
                pibs_input.BrushStamp      = _BrushStamp;
                pibs_input.brushStampStronger = _BrushStampStronger;
                pibs_input.brushAngleRad = _BrushAngleRad;
                pibs_input.brushRoundness01 = _BrushRoundness01;
                pibs_input.symmetryMode = _SymmetryMode;
                pibs_input.MirrorPrevNewBrushScreenCoord = _MirrorPrevNewBrushScreenCoord;
                pibs_input.symmetryMirrorAngleDeltaRad = _SymmetryMirrorAngleDeltaRad;
                pibs_input.fragScreenSpaceUV_mirror = mirrorUV;
                pibs_input.normalDotView_mirror = normalDotViewM;
                pibs_input.primaryGate01 = gateP; // folds visibility, occlusion and depth falloff
                pibs_input.mirrorGate01 = gateM;

                pibs_input.currentBrushPath01  =  SAMPLE_TEXTURE_OR_ARRAY(_PrevBrushPathTex, uv_withSliceIx).r;
                pibs_input.normalDotView =   _FadeByNormal==0?  1 : dot(normalize(i.worldNormal), normalize(i.worldViewDir));

                float strokeVal = _StampCount > 0 ? PaintInBrushStroke_Splotches(pibs_input, _StampPosSizeStr, _StampCount) : PaintInBrushStroke(pibs_input);
                return strokeVal; //[0,1]. Gates (incl. depth falloff) are already folded into primaryGate01 / mirrorGate01.
            }
            ENDCG
        }//end Pass
    }
    FallBack "Diffuse"
} 
