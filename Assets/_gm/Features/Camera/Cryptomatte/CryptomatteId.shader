Shader "Hidden/SPZ/CryptomatteId" {
	SubShader {
		Tags { "RenderType"="Opaque" }
		Pass {
			ZWrite On
			ZTest LEqual
			Cull Back
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float _CryptoId;
			struct v2f { float4 pos : SV_POSITION; };
			v2f vert(appdata_base v) {
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				return o;
			}
			float4 frag(v2f i) : SV_Target {
				return float4(_CryptoId, 1, 0, 0);
			}
			ENDCG
		}
	}
}
