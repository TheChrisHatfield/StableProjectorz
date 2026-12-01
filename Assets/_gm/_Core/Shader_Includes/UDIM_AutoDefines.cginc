#ifndef UDIM_AUTODEFS
#define UDIM_AUTODEFS

    //UDIM is the location of UV, that can also be outside of [0,1] range.
    //This allows artists to keep uvs of character in several textures.

    // these defines typically affect number
    // of vertices emitted during geom() shader. 
    // So they have to be mutually exclusive.
    #if defined(NUM_SLICES_UPTO_24)
        #if !defined(UVtoUdimArrSize)
            #define UVtoUdimArrSize 24
        #endif

    #elif defined(NUM_SLICES_UPTO_16)
        #if !defined(UVtoUdimArrSize)
            #define UVtoUdimArrSize 16
        #endif
         
    #else 
        #if !defined(NUM_SLICES_UPTO_8)
            #define NUM_SLICES_UPTO_8
        #endif
        #if !defined(UVtoUdimArrSize)
            #define UVtoUdimArrSize 8
        #endif 
    #endif


    // each float contains (minXY, maxXY) entry of each UDIM.
    // Udims processed in this shader might be scattered in different locations,
    // So we'll use this array to find out which one we use.
    // NOTICE: Always using max size (24), because unity can't adjust count 
    // (between 8 and 24) on the fly. Even if we were to put it in the #ifdef.
    float4 _UV_toUdimIx[24];

    //returns -1 if not found in the array, else returns index [0,7]
    int uv_to_renderTargIX(float2 uv){
        int index = -1;
        float foundMatch = 0;
        for (int i=0; i<UVtoUdimArrSize; i++){
            float4 udimEntry = _UV_toUdimIx[i];
            float2 minXY = udimEntry.xy;
            float2 maxXY = udimEntry.zw;

            float2 mask = step(minXY, uv)*step(uv, maxXY);
            float isFound = float(mask.x*mask.y);
            foundMatch += isFound;
            index = max(index, i*isFound);
        }
        return foundMatch>0.01f ?  index : -1;
    }

    // Integer origin (x,y) of the UDIM box written by RenderUdims.Init_Udim_shaderCoords
    // (min = origin-eps). This is the per-tile offset native UDIM UVs already live at:
    // 1002 → (1,0). Import does not store a second copy on the mesh.
    float2 udimSectorOrigin(int sliceIx){
        float4 e = _UV_toUdimIx[sliceIx];
        return max(0, floor(e.xy + 0.5));
    }

    float2 loopUV(float2 uv){
        // Subtract the matched tile origin, not frac(). frac() at U=1.0 is local 0.999
        // (offset 0,0) while uv_to_renderTargIX already assigned that vertex to 1002 —
        // a full-width shift on the left of every extra tile. 1002 must sample uv-(1,0).
        int ix = uv_to_renderTargIX(uv);
        if (ix < 0) {
            return uv < 0 ? frac(min(uv+0.000001, 0))
                          : frac(max(0, uv-0.000001));
        }
        return saturate(uv - udimSectorOrigin(ix));
    }

    // the exact number of UDIMS currently used. Set by script. 
    // Helps to know number of slices in our TextureArrays.
    int _NumUDIM; 


    #undef UVtoUdimArrSize //only to be mentioned in this cginc.
#endif