#ifndef ISO_FOG_INCLUDED
#define ISO_FOG_INCLUDED

// Player vision fog + day/night lighting shared by all world shaders.
// _IsoFogTex: a = 0 visible, darkness = remembered, 1 = never seen; r = lit by the flashlight beam.
// _IsoFogRect: xy = world origin of the texture, zw = 1 / world size.
// _IsoAmbient: rgb = day/night ambient colour (a = 0 means "not set": full white).
sampler2D _IsoFogTex;
float4 _IsoFogRect;
float _IsoFogOn;
float4 _IsoAmbient;

float3 IsoLight(float2 wp)
{
    float3 amb = _IsoAmbient.a > 0.5 ? _IsoAmbient.rgb : float3(1, 1, 1);
    if (_IsoFogOn < 0.5) return amb;
    float2 uv = (wp - _IsoFogRect.xy) * _IsoFogRect.zw;
    if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) return float3(0, 0, 0);
    float4 f = tex2D(_IsoFogTex, uv);
    float3 lit = lerp(amb, float3(1.0, 0.96, 0.85), f.r);
    return lit * (1.0 - f.a);
}

// kept for older shaders
float IsoFog(float2 wp)
{
    float3 l = IsoLight(wp);
    return max(l.r, max(l.g, l.b));
}

#endif
