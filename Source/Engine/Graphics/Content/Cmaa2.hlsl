// Conservative Morphological Anti-Aliasing 2 on the graded picture, ported from Intel's CMAA2.hlsl (Copyright (c) 2018 Intel
// Corporation, Apache License 2.0, see THIRD-PARTY-NOTICES.md) for one sample a pixel, with the threshold of its highest quality.
// EdgesMain finds the edges right of and below every pixel by colour (its colour path, not its default, luma), drops those a stronger edge crosses (local contrast
// adaptation, which keeps texture and text), packs a quad's sixteen edge bits into one word and lists every pixel on a corner.
// ShapesMain, one thread a listed pixel, blends the small shapes with their neighbours and follows the long Z shapes along
// their edge, and links every blended colour into its quad's list. ApplyMain copies the picture and gives each pixel with
// entries their weighted mean. Changed from the original: the dispatch's group count is counted with the candidates, so no
// pass computes it; the last step is a draw into the output and not a compute pass writing into the source; all working
// memory is one buffer (control words, a quad's edges and list head, candidates, items).

Texture2D Textures[] : register(t0, space1);
ByteAddressBuffer Buffers[] : register(t0, space2);
RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct Cmaa2Constants
{
    uint Source;
    uint Work;
    uint Width;
    uint Height;
    uint Candidates;
    uint CandidateLimit;
    uint Items;
    uint ItemLimit;
};

[[vk::push_constant]] ConstantBuffer<Cmaa2Constants> Pass : register(b0, space0);

static const uint GroupsOffset = 0;
static const uint CandidateCountOffset = 12;
static const uint ItemCountOffset = 16;
static const uint QuadsOffset = 32;
static const uint NoLink = 0xFFFFFFFF;
static const uint ShapeThreads = 128;
static const int QuadsAcross = 16;
static const int QuadsKept = QuadsAcross - 2;
static const float EdgeThreshold = 0.05;
static const float LocalContrastAmount = 0.10;
static const float SimpleShapeBlur = 0.10;
static const float MaxLineLength = 86;
static const float SymmetryCorrection = 0.22;
static const float Dampening = 0.15;

int2 Size()
{
    return int2(Pass.Width, Pass.Height);
}

uint QuadOffset(int2 quad)
{
    uint across = (Pass.Width + 1) / 2;
    return QuadsOffset + 8 * (quad.y * across + quad.x);
}

float3 LoadColor(int2 pixel)
{
    int2 inside = clamp(pixel, int2(0, 0), Size() - 1);
    return Textures[Pass.Source].Load(int3(inside, 0)).rgb;
}

// The colour edges are judged by, roughly gamma-compressed as the original does.
float3 LoadEdgeColor(int2 pixel)
{
    float3 color = LoadColor(pixel);
    return sqrt(color);
}

// How far two colours are apart, each channel by its Rec. 601 weight: the original's colour path, which also finds an edge
// between two colours of one brightness (a red roof on grey paving), where its default, luma, finds none.
float EdgeDifference(float3 a, float3 b)
{
    float3 difference = abs(a - b);
    return dot(difference, float3(0.299, 0.587, 0.114));
}

// A pixel's edges: 1 right, 2 below, 4 left, 8 above.
uint LoadEdges(int2 pixel)
{
    if (any(pixel < 0) || any(pixel >= Size()))
    {
        return 0;
    }

    uint packed = RWBuffers[Pass.Work].Load(QuadOffset(pixel >> 1));
    uint shift = ((pixel.x & 1) + (pixel.y & 1) * 2) * 4;
    return (packed >> shift) & 0xF;
}

float4 UnpackEdges(uint value)
{
    return float4((value & 1) != 0, (value & 2) != 0, (value & 4) != 0, (value & 8) != 0);
}

uint PackColor(float3 color)
{
    uint3 steps = uint3(saturate(sqrt(color)) * 1023 + 0.5);
    return steps.x | (steps.y << 10) | (steps.z << 20);
}

float3 UnpackColor(uint value)
{
    float3 steps = float3(value & 1023, (value >> 10) & 1023, (value >> 20) & 1023) / 1023;
    return steps * steps;
}

[numthreads(1, 1, 1)]
void ClearMain()
{
    RWBuffers[Pass.Work].Store3(GroupsOffset, uint3(0, 1, 1));
    RWBuffers[Pass.Work].Store2(CandidateCountOffset, uint2(0, 0));
}

groupshared float4 SharedBelow[QuadsAcross * QuadsAcross];
groupshared float4 SharedRight[QuadsAcross * QuadsAcross];

// A quad's four (right, below) differences from the group's memory.
void LoadQuad(uint address, out float2 e00, out float2 e10, out float2 e01, out float2 e11)
{
    float4 below = SharedBelow[address];
    float4 right = SharedRight[address];
    e00 = float2(right.x, below.x);
    e10 = float2(right.y, below.y);
    e01 = float2(right.z, below.z);
    e11 = float2(right.w, below.w);
}

float LocalContrastRight(int x, int y, in float2 around[4][4])
{
    float most = max(max(around[x + 1][y + 0].y, around[x + 1][y + 1].y), max(around[x + 2][y + 0].y, around[x + 2][y + 1].y));
    return most * LocalContrastAmount;
}

float LocalContrastBelow(int x, int y, in float2 around[4][4])
{
    float most = max(max(around[x + 0][y + 1].x, around[x + 1][y + 1].x), max(around[x + 0][y + 2].x, around[x + 1][y + 2].x));
    return most * LocalContrastAmount;
}

[numthreads(QuadsAcross, QuadsAcross, 1)]
void EdgesMain(uint3 groupId : SV_GroupID, uint3 threadId : SV_GroupThreadID)
{
    // Groups overlap by a quad on every side, so each thread finds its neighbours' differences in the group's memory.
    int2 quad = int2(groupId.xy) * QuadsKept + int2(threadId.xy) - 1;
    int2 pixel = quad * 2;
    uint row = QuadsAcross;
    uint address = threadId.x + threadId.y * row;
    int2 quads = (Size() + 1) / 2;
    bool kept = threadId.x > 0 && threadId.x < QuadsAcross - 1 && threadId.y > 0 && threadId.y < QuadsAcross - 1 && all(quad < quads);

    float3 colors[8];
    for (int index = 0; index < 8; index++)
    {
        colors[index] = LoadEdgeColor(pixel + int2(index % 3, index / 3));
    }

    float2 qe0 = float2(EdgeDifference(colors[0], colors[1]), EdgeDifference(colors[0], colors[3]));
    float2 qe1 = float2(EdgeDifference(colors[1], colors[2]), EdgeDifference(colors[1], colors[4]));
    float2 qe2 = float2(EdgeDifference(colors[3], colors[4]), EdgeDifference(colors[3], colors[6]));
    float2 qe3 = float2(EdgeDifference(colors[4], colors[5]), EdgeDifference(colors[4], colors[7]));
    SharedRight[address] = float4(qe0.x, qe1.x, qe2.x, qe3.x);
    SharedBelow[address] = float4(qe0.y, qe1.y, qe2.y, qe3.y);
    GroupMemoryBarrierWithGroupSync();
    if (!kept)
    {
        return;
    }

    uint packed = 0;
    float2 topRow = SharedBelow[address - row].zw;
    float2 leftColumn = SharedRight[address - 1].yw;
    bool some = any(float4(qe0, qe1) + float4(qe2, qe3) + float4(topRow, leftColumn) != 0);
    if (some)
    {
        float2 d0;
        float2 d1;
        float2 d2;
        float2 around[4][4];
        for (int x = 0; x < 4; x++)
        {
            for (int y = 0; y < 4; y++)
            {
                around[x][y] = float2(0, 0);
            }
        }

        LoadQuad(address - row - 1, d0, d1, d2, around[0][0]);
        LoadQuad(address - row, d0, d1, around[1][0], around[2][0]);
        LoadQuad(address - row + 1, d0, d1, around[3][0], d2);
        LoadQuad(address - 1, d0, around[0][1], d1, around[0][2]);
        LoadQuad(address + 1, around[3][1], d0, around[3][2], d1);
        LoadQuad(address - 1 + row, d0, around[0][3], d1, d2);
        LoadQuad(address + row, around[1][3], around[2][3], d0, d1);
        around[1][1] = qe0;
        around[2][1] = qe1;
        around[1][2] = qe2;
        around[2][2] = qe3;

        topRow.x = (topRow.x - LocalContrastBelow(0, -1, around)) > EdgeThreshold;
        topRow.y = (topRow.y - LocalContrastBelow(1, -1, around)) > EdgeThreshold;
        leftColumn.x = (leftColumn.x - LocalContrastRight(-1, 0, around)) > EdgeThreshold;
        leftColumn.y = (leftColumn.y - LocalContrastRight(-1, 1, around)) > EdgeThreshold;
        float4 ce[4];
        ce[0].x = (qe0.x - LocalContrastRight(0, 0, around)) > EdgeThreshold;
        ce[0].y = (qe0.y - LocalContrastBelow(0, 0, around)) > EdgeThreshold;
        ce[1].x = (qe1.x - LocalContrastRight(1, 0, around)) > EdgeThreshold;
        ce[1].y = (qe1.y - LocalContrastBelow(1, 0, around)) > EdgeThreshold;
        ce[2].x = (qe2.x - LocalContrastRight(0, 1, around)) > EdgeThreshold;
        ce[2].y = (qe2.y - LocalContrastBelow(0, 1, around)) > EdgeThreshold;
        ce[3].x = (qe3.x - LocalContrastRight(1, 1, around)) > EdgeThreshold;
        ce[3].y = (qe3.y - LocalContrastBelow(1, 1, around)) > EdgeThreshold;
        ce[0].z = leftColumn.x;
        ce[1].z = ce[0].x;
        ce[2].z = leftColumn.y;
        ce[3].z = ce[2].x;
        ce[0].w = topRow.x;
        ce[1].w = topRow.y;
        ce[2].w = ce[0].y;
        ce[3].w = ce[1].y;
        for (uint corner = 0; corner < 4; corner++)
        {
            float4 edges = ce[corner];
            int2 place = pixel + int2(corner & 1, corner >> 1);
            bool candidate = (edges.x * edges.y + edges.y * edges.z + edges.z * edges.w + edges.w * edges.x) != 0;
            if (candidate)
            {
                uint slot;
                RWBuffers[Pass.Work].InterlockedAdd(CandidateCountOffset, 1, slot);
                if (slot < Pass.CandidateLimit)
                {
                    RWBuffers[Pass.Work].Store(Pass.Candidates + 4 * slot, (place.x << 16) | place.y);
                    if ((slot % ShapeThreads) == 0)
                    {
                        uint groups;
                        RWBuffers[Pass.Work].InterlockedAdd(GroupsOffset, 1, groups);
                    }
                }
            }

            packed |= (uint)dot(edges, float4(1, 2, 4, 8)) << (corner * 4);
        }
    }

    RWBuffers[Pass.Work].Store2(QuadOffset(quad), uint2(packed, NoLink));
}

// Links a pixel's blended colour into its quad's list; a full list leaves the pixel as it was.
void StoreColor(int2 pixel, float3 color, bool longShape)
{
    uint slot;
    RWBuffers[Pass.Work].InterlockedAdd(ItemCountOffset, 1, slot);
    if (slot >= Pass.ItemLimit)
    {
        return;
    }

    uint corner = (pixel.y & 1) * 2 + (pixel.x & 1);
    uint link = slot | (corner << 30);
    if (longShape)
    {
        link |= 1u << 26;
    }

    uint before;
    RWBuffers[Pass.Work].InterlockedExchange(QuadOffset(pixel >> 1) + 4, link, before);
    RWBuffers[Pass.Work].Store2(Pass.Items + 8 * slot, uint2(before, PackColor(color)));
}

float4 SimpleShapeBlend(float4 edges, float4 edgesLeft, float4 edgesRight, float4 edgesTop, float4 edgesBottom)
{
    float fromRight = edges.r;
    float fromBelow = edges.g;
    float fromLeft = edges.b;
    float fromAbove = edges.a;
    float blur = SimpleShapeBlur;
    float count = dot(edges, float4(1, 1, 1, 1));
    float allAround = dot(edgesLeft.bga + edgesRight.rga + edgesTop.rba + edgesBottom.rgb, float3(1, 1, 1));
    if (count == 2)
    {
        blur *= 0.75;
        float k = 0.9;
        fromRight += k * (edges.g * edgesTop.r * (1.0 - edgesLeft.g) + edges.a * edgesBottom.r * (1.0 - edgesLeft.a));
        fromBelow += k * (edges.b * edgesRight.g * (1.0 - edgesTop.b) + edges.r * edgesLeft.g * (1.0 - edgesTop.r));
        fromLeft += k * (edges.a * edgesBottom.b * (1.0 - edgesRight.a) + edges.g * edgesTop.b * (1.0 - edgesRight.g));
        fromAbove += k * (edges.r * edgesLeft.a * (1.0 - edgesBottom.r) + edges.b * edgesRight.a * (1.0 - edgesBottom.b));
    }

    // Less where many edges lie around: text and texture detail.
    blur *= saturate(1.30 - allAround / 10.0);
    return float4(fromLeft, fromAbove, fromRight, fromBelow) * blur;
}

void DetectZs(float4 edges, float4 edgesM1P0, float4 edgesP1P0, float4 edgesP2P0, out float invertedScore, out float normalScore)
{
    invertedScore = edges.r * edges.g * edgesP1P0.a;
    invertedScore *= 2.0 + (edgesM1P0.g + edgesP2P0.a) - (edges.a + edgesP1P0.g) - 0.7 * (edgesP2P0.g + edgesM1P0.a + edges.b + edgesP1P0.r);
    normalScore = edges.r * edges.a * edgesP1P0.g;
    normalScore *= 2.0 + (edgesM1P0.a + edgesP2P0.g) - (edges.g + edgesP1P0.a) - 0.7 * (edgesP2P0.a + edgesM1P0.g + edges.b + edgesP1P0.r);
}

void FindLineLengths(out float left, out float right, int2 pixel, bool horizontal, bool inverted, int2 stepRight)
{
    uint traceLeft = 0x04;
    uint traceRight = 0x01;
    if (horizontal)
    {
        traceLeft = 0x08;
        traceRight = 0x02;
    }

    if (inverted)
    {
        uint swapped = traceLeft;
        traceLeft = traceRight;
        traceRight = swapped;
    }

    bool continueLeft = true;
    bool continueRight = true;
    left = 1;
    right = 1;
    for (int step = 0; step < 128; step++)
    {
        uint edgeLeft = LoadEdges(pixel - stepRight * int(left));
        uint edgeRight = LoadEdges(pixel + stepRight * (int(right) + 1));
        continueLeft = continueLeft && ((edgeLeft & traceLeft) == traceLeft);
        continueRight = continueRight && ((edgeRight & traceRight) == traceRight);
        left += continueLeft;
        right += continueRight;
        float longest = max(right, left);
        if (!continueLeft && !continueRight)
        {
            longest = MaxLineLength;
        }

        if (longest >= min(MaxLineLength, 1.25 * min(right, left) - 0.25))
        {
            break;
        }
    }
}

void BlendZs(int2 pixel, bool horizontal, bool inverted, float quality, float left, float right, int2 stepRight)
{
    int2 blendDirection = int2(-1, 0);
    if (horizontal)
    {
        blendDirection = int2(0, -1);
    }

    if (inverted)
    {
        blendDirection = -blendDirection;
    }

    float leftOdd = SymmetryCorrection * fmod(left, 2);
    float rightOdd = SymmetryCorrection * fmod(right, 2);
    float dampen = saturate((left + right - quality) * Dampening);
    float from = -floor((left + 1) / 2) + 1.0;
    float to = floor((right + 1) / 2);
    float total = to - from + 1 - leftOdd - rightOdd;
    float lerpStep = 1.0 / total;
    float lerpFrom = (0.5 - leftOdd - from) * lerpStep;
    for (float i = from; i <= to; i++)
    {
        float second = i > 0;
        float sourceOffset = 1.0 - second * 2.0;
        float amount = ((lerpStep * i + lerpFrom) * sourceOffset + second) * dampen;
        int2 place = pixel + stepRight * int(i);
        float3 center = LoadColor(place);
        float3 other = LoadColor(place + blendDirection * int(sourceOffset));
        StoreColor(place, lerp(center, other, amount), true);
    }
}

[numthreads(ShapeThreads, 1, 1)]
void ShapesMain(uint3 id : SV_DispatchThreadID)
{
    uint count = min(RWBuffers[Pass.Work].Load(CandidateCountOffset), Pass.CandidateLimit);
    if (id.x >= count)
    {
        return;
    }

    uint packed = RWBuffers[Pass.Work].Load(Pass.Candidates + 4 * id.x);
    int2 pixel = int2(packed >> 16, packed & 0xFFFF);
    float4 edges = UnpackEdges(LoadEdges(pixel));
    float4 edgesLeft = UnpackEdges(LoadEdges(pixel + int2(-1, 0)));
    float4 edgesRight = UnpackEdges(LoadEdges(pixel + int2(1, 0)));
    float4 edgesBottom = UnpackEdges(LoadEdges(pixel + int2(0, 1)));
    float4 edgesTop = UnpackEdges(LoadEdges(pixel + int2(0, -1)));

    float4 blend = SimpleShapeBlend(edges, edgesLeft, edgesRight, edgesTop, edgesBottom);
    float3 color = LoadColor(pixel) * (1.0 - dot(blend, float4(1, 1, 1, 1)));
    if (blend.x > 0)
    {
        color += blend.x * LoadColor(pixel + int2(-1, 0));
    }

    if (blend.y > 0)
    {
        color += blend.y * LoadColor(pixel + int2(0, -1));
    }

    if (blend.z > 0)
    {
        color += blend.z * LoadColor(pixel + int2(1, 0));
    }

    if (blend.w > 0)
    {
        color += blend.w * LoadColor(pixel + int2(0, 1));
    }

    StoreColor(pixel, color, false);

    float invertedScore;
    float normalScore;
    bool horizontal = true;
    float4 edgesP2P0 = UnpackEdges(LoadEdges(pixel + int2(2, 0)));
    DetectZs(edges, edgesLeft, edgesRight, edgesP2P0, invertedScore, normalScore);
    float best = max(invertedScore, normalScore);
    bool inverted = invertedScore > normalScore;
    edgesP2P0 = UnpackEdges(LoadEdges(pixel + int2(0, -2)));
    DetectZs(edges.argb, edgesBottom.argb, edgesTop.argb, edgesP2P0.argb, invertedScore, normalScore);
    float upright = max(invertedScore, normalScore);
    if (upright > best)
    {
        best = upright;
        horizontal = false;
        inverted = invertedScore > normalScore;
    }

    if (best > 0)
    {
        // 0 for a whole shape, more where edges are missing: the line is trusted that much less.
        float quality = floor(clamp(4.0 - best, 0.0, 3.0));
        int2 stepRight = int2(0, -1);
        if (horizontal)
        {
            stepRight = int2(1, 0);
        }

        float left;
        float right;
        FindLineLengths(left, right, pixel, horizontal, inverted, stepRight);
        left -= quality;
        right -= quality;
        if (left + right >= 5.0)
        {
            BlendZs(pixel, horizontal, inverted, quality, left, right, stepRight);
        }
    }
}

float4 VertexMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(corner * 2 - 1, 0, 1);
}

float4 ApplyMain(float4 position : SV_Position) : SV_Target
{
    int2 pixel = int2(position.xy);
    float4 source = Textures[Pass.Source].Load(int3(pixel, 0));
    uint corner = (pixel.y & 1) * 2 + (pixel.x & 1);
    uint link = Buffers[Pass.Work].Load(QuadOffset(pixel >> 1) + 4);
    float4 sum = float4(0, 0, 0, 0);
    for (int index = 0; link != NoLink && index < 32; index++)
    {
        uint2 item = Buffers[Pass.Work].Load2(Pass.Items + 8 * (link & 0x3FFFFFF));
        if ((link >> 30) == corner)
        {
            float weight = 0.8 + ((link >> 26) & 1);
            sum += float4(UnpackColor(item.y) * weight, weight);
        }

        link = item.x;
    }

    if (sum.a == 0)
    {
        return source;
    }

    return float4(sum.rgb / sum.a, source.a);
}
