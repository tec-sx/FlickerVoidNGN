// Blends the joints that move a skinned vertex: shared by the skinning compute shader, which poses vertex buffers, and the
// instanced vertex shaders, which skin as they draw. Joints are dual quaternions, two float4s each (the rotation, then half the
// translation times it), read from a byte address buffer at a byte offset; scales, when a character has scaled joints, are a
// float4 run (x, y, z, unused) beside them, applied in the bind pose's space before the joints turn and move the vertex.
// A vertex's skin is its joints as 16-bit indices, then its weights as 8-bit fractions of 255, strongest first. Morphs move the
// vertex in the bind pose first, each by its weight in the pose.

#ifndef SKIN_BLEND_HLSLI
#define SKIN_BLEND_HLSLI

static const uint SkinNoScales = 0xFFFFFFFF;
static const uint SkinNoMorphs = 0xFFFFFFFF;
static const uint SkinMorphDeltaSize = 28;
static const uint SkinDualQuaternion = 0;
static const uint SkinLinear = 1;
static const uint SkinMixed = 2;

struct SkinInput
{
    // Where the part's skin starts in the buffer.
    uint Start;
    uint Influences;
    uint MaxWeights;
    uint Method;
    uint JointsOffset;
    uint ScalesOffset;
};

float3 SkinRotate(float4 rotation, float3 value)
{
    float3 turned = cross(rotation.xyz, value) + (rotation.w * value);
    return value + (2 * cross(rotation.xyz, turned));
}

float3 SkinTranslation(float4 real, float4 dual)
{
    return 2 * ((real.w * dual.xyz) - (dual.w * real.xyz) + cross(real.xyz, dual.xyz));
}

void SkinRead(ByteAddressBuffer skins, uint start, uint vertex, uint influences, out uint joints[8], out float weights[8])
{
    uint stride = influences * 3;
    uint offset = start + vertex * stride;
    uint packedJoints[4];
    uint packedWeights[2];
    if (influences == 8)
    {
        uint4 jointWords = skins.Load4(offset);
        uint2 weightWords = skins.Load2(offset + 16);
        packedJoints[0] = jointWords.x;
        packedJoints[1] = jointWords.y;
        packedJoints[2] = jointWords.z;
        packedJoints[3] = jointWords.w;
        packedWeights[0] = weightWords.x;
        packedWeights[1] = weightWords.y;
    }
    else
    {
        uint2 jointWords = skins.Load2(offset);
        packedJoints[0] = jointWords.x;
        packedJoints[1] = jointWords.y;
        packedJoints[2] = 0;
        packedJoints[3] = 0;
        packedWeights[0] = skins.Load(offset + 8);
        packedWeights[1] = 0;
    }

    [unroll]
    for (uint slot = 0; slot < 8; slot++)
    {
        uint jointWord = packedJoints[slot / 2];
        joints[slot] = (jointWord >> ((slot % 2) * 16)) & 0xFFFF;
        uint weightWord = packedWeights[slot / 4];
        weights[slot] = ((weightWord >> ((slot % 4) * 8)) & 0xFF) / 255.0;
    }
}

// Adds the morphs' moves to a vertex in the bind pose, before its joints move it: the part's moves start at morphsOffset in the
// skin (where their entries start, then each vertex's first entry, with one more after the last), each entry a morph, then the
// change of the position and the normal at full weight, weighed by the pose's weight for that morph from weightsOffset in the
// joints. Nothing moves for a part without morphs or a pose without weights.
void SkinMorph(ByteAddressBuffer skins, ByteAddressBuffer joints, uint vertex, uint morphsOffset, uint weightsOffset, inout float3 position, inout float3 normal)
{
    if (morphsOffset == SkinNoMorphs || weightsOffset == SkinNoMorphs)
    {
        return;
    }

    uint deltas = skins.Load(morphsOffset);
    uint first = skins.Load(morphsOffset + 4 + (vertex * 4));
    uint end = skins.Load(morphsOffset + 8 + (vertex * 4));
    for (uint entry = first; entry < end; entry++)
    {
        uint offset = deltas + (entry * SkinMorphDeltaSize);
        uint morph = skins.Load(offset);
        float weight = asfloat(joints.Load(weightsOffset + (morph * 4)));
        position += weight * skins.Load<float3>(offset + 4);
        normal += weight * skins.Load<float3>(offset + 16);
    }
}

// How much of the vertex blends as dual quaternions: 1 for that method, 0 for linear, and for a mixed part its own byte, four
// to a word from blendsOffset in the skin.
float SkinMethodBlend(ByteAddressBuffer skins, uint vertex, uint method, uint blendsOffset)
{
    if (method == SkinLinear)
    {
        return 0;
    }

    if (method == SkinMixed)
    {
        uint word = skins.Load(blendsOffset + ((vertex / 4) * 4));
        return ((word >> ((vertex % 4) * 8)) & 0xFF) / 255.0;
    }

    return 1;
}

// Poses a vertex's position and normal; blend is 1 for dual quaternions, 0 for linear, between them for a mixed part.
void SkinVertex(ByteAddressBuffer joints, ByteAddressBuffer skins, uint vertex, SkinInput input, float blend, inout float3 position, inout float3 normal)
{
    uint indices[8];
    float weights[8];
    SkinRead(skins, input.Start, vertex, input.Influences, indices, weights);
    uint count = min(input.Influences, input.MaxWeights);
    float total = 0;
    for (uint slot = 0; slot < count; slot++)
    {
        total += weights[slot];
    }

    float normalizer = total > 0 ? 1.0 / total : 1.0;
    float3 scaledPosition = position;
    float3 scaledNormal = normal;
    if (input.ScalesOffset != SkinNoScales)
    {
        scaledPosition = 0;
        scaledNormal = 0;
        for (uint slot = 0; slot < count; slot++)
        {
            float weight = weights[slot] * normalizer;
            float3 scale = joints.Load<float4>(input.ScalesOffset + (indices[slot] * 16)).xyz;
            // A joint scaled to nothing hides its vertices; its normals keep their way rather than dividing by zero.
            float3 safeScale = select(abs(scale) < 1e-6, 1.0, scale);
            scaledPosition += weight * scale * position;
            scaledNormal += weight * normal / safeScale;
        }
    }

    float4 firstReal = joints.Load<float4>(input.JointsOffset + (indices[0] * 32));
    float4 real = 0;
    float4 dual = 0;
    float3x4 skinMatrix = 0;
    for (uint slot = 0; slot < count; slot++)
    {
        float weight = weights[slot] * normalizer;
        uint offset = input.JointsOffset + (indices[slot] * 32);
        float4 jointReal = joints.Load<float4>(offset);
        float4 jointDual = joints.Load<float4>(offset + 16);
        if (blend > 0)
        {
            float sign = dot(jointReal, firstReal) < 0 ? -1.0 : 1.0;
            real += jointReal * (weight * sign);
            dual += jointDual * (weight * sign);
        }

        if (blend < 1)
        {
            float3 translation = SkinTranslation(jointReal, jointDual);
            float3 column0 = SkinRotate(jointReal, float3(1, 0, 0));
            float3 column1 = SkinRotate(jointReal, float3(0, 1, 0));
            float3 column2 = SkinRotate(jointReal, float3(0, 0, 1));
            skinMatrix += weight * float3x4(float4(column0.x, column1.x, column2.x, translation.x), float4(column0.y, column1.y, column2.y, translation.y), float4(column0.z, column1.z, column2.z, translation.z));
        }
    }

    float3 dualPosition = scaledPosition;
    float3 dualNormal = scaledNormal;
    if (blend > 0)
    {
        float inverseLength = 1.0 / length(real);
        real *= inverseLength;
        dual *= inverseLength;
        dualPosition = SkinRotate(real, scaledPosition) + SkinTranslation(real, dual);
        dualNormal = SkinRotate(real, scaledNormal);
    }

    float3 linearPosition = scaledPosition;
    float3 linearNormal = scaledNormal;
    if (blend < 1)
    {
        linearPosition = mul(skinMatrix, float4(scaledPosition, 1));
        linearNormal = mul((float3x3)skinMatrix, scaledNormal);
    }

    position = lerp(linearPosition, dualPosition, blend);
    float3 posedNormal = lerp(linearNormal, dualNormal, blend);
    float normalLength = length(posedNormal);
    normal = normalLength > 0 ? posedNormal / normalLength : normal;
}

#endif
