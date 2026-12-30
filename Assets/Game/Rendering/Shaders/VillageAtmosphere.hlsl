#ifndef VILLAGE_ATMOSPHERE_INCLUDED
#define VILLAGE_ATMOSPHERE_INCLUDED

// x = cloud opacity, y = wetness, z = low mist, w = suspended dust
float4 _VillageWeather;
half4 _VillageRoadTint;    // rgb = regional road surface tint, a = style blend
half4 _VillageRoadCrevice; // rgb = regional mortar/crevice color, a = extra damp/frost sheen
half4 _VillageWallTint;    // rgb = subtle regional street facade tint, a = blend weight
float4 _CastWave;   // ground centre xz, radius, strength
float4 _CastOrigin; // world position, inverse squared radius
half4 _CastLight;   // hue, envelope
TEXTURE2D(_VillageNoise);
SAMPLER(sampler_VillageNoise);

half VillageCloud(float3 p, half3 sun)
{
    // Project onto one plane so cloud shadows meet across roofs, walls and roads.
    float2 plane = p.xz - sun.xz * (p.y / max(.28h, sun.y));
    float2 uv = plane * .011 + float2(-.006, .002) * _Time.y;
    half value = SAMPLE_TEXTURE2D(_VillageNoise, sampler_VillageNoise, uv).r;
    return smoothstep(.42h, .61h, value) * _VillageWeather.x;
}

half3 VillageSun(half cover)
{
    return 1.0h - half3(.73h,.56h,.32h) * cover;
}

half3 VillageAir(half3 rgb, float3 p, half fog)
{
    float3 ray = p - _WorldSpaceCameraPos;
    float dist = max(length(ray), .01);
    half horizon = saturate(1.0 - abs(ray.y) / dist * 1.75);
    // Keep foreground (0..18m) razor-sharp, gently build Genshin aerial perspective across distant roofs & Hokage Cliff!
    half density = .20h + .15h * horizon + .32h * _VillageWeather.z;
    half scatter = density * (1.0h - exp2(-max(0.0, dist - 14.0) * .0125));
    half3 haze = unity_FogColor.rgb * lerp(half3(.68h,.82h,1.02h),half3(1.08h,.94h,.80h),_VillageWeather.w);
    // Luminous golden Genshin Mie sun-haze scattering wrapping distant silhouettes toward the sun
    half facing = saturate(dot(ray / dist, _MainLightPosition.xyz));
    half glare = facing * facing;
    half sunShaft = (glare * glare * .24h + glare * .07h) * (1.0h - _VillageWeather.y * .85h);
    haze += _MainLightColor.rgb * half3(1.08h, .94h, .74h) * sunShaft;
    half3 color = MixFog(lerp(rgb,haze,scatter),fog);
    // Keep the focal plane bright and pull down the distant scenery briefly.
    UNITY_BRANCH if (_CastLight.w > .001h)
    {
        float3 d = p - _CastOrigin.xyz;
        half local = saturate(1 - dot(d,d) * _CastOrigin.w * .36);
        half background = (1-local) * _CastLight.w;
        color *= 1 - background * half3(.27h,.24h,.19h);
        float edgeDistance = length(p.xz - _CastWave.xy) - _CastWave.z;
        half bounce = saturate(1 - abs(d.y)*.46);
        half front = exp2(-3.5 * edgeDistance * edgeDistance) * bounce * _CastWave.w;
        color += _CastLight.rgb * (.14h * local * local * _CastLight.w + .35h * front);
    }
    return color;
}
#endif
