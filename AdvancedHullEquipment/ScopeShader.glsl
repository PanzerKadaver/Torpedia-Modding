// Advanced Hull Equipment: what the mod adds to the game's sonar shader, in memory (ScopeShader.cs). Each block goes before or after
// the one line of the game that starts as its mark says. The value "running" that the game gives holds more here: the beams (0 when
// off, 1, or 2 opposite ones) + 4 x error + 64 when the heading of the error is lit.
// @before void main()
// <errors> (the texts and the frames of the errors, written by ScreenErrors.cs)

// The errors, drawn on the tube itself, so that it bends, jitters and flickers with the rest.
// The orange of the console's lamp. The bloom of SonarCrt.comp lights a full patch much more than a letter.
const vec3 ERROR_LETTER = vec3(0.96, 0.52, 0.15);
const vec3 ERROR_PATCH = vec3(0.78, 0.41, 0.11);
const vec3 ERROR_DARK = vec3(0.03, 0.03, 0.03);

// A line of text centred on x = 0, the top of its capitals at y = 0, in dots; read between the four nearest ones.
float errorLine(int line, vec2 q)
{
    ivec4 row = ERROR_LINES[line];
    int words = (row.y + 31) >> 5;
    vec2 at = q + vec2(float(row.y) * 0.5, float(-row.z)) - 0.5;
    ivec2 cell = ivec2(floor(at));
    vec2 part = at - vec2(cell);
    float ink = 0.0;
    for (int i = 0; i < 4; i++)
    {
        ivec2 to = ivec2(i & 1, i >> 1);
        ivec2 d = cell + to;
        if (d.x < 0 || d.y < 0 || d.x >= row.y || d.y >= row.w)
            continue;
        uint word = ERROR_DOTS[row.x + d.y * words + (d.x >> 5)];
        vec2 share = mix(1.0 - part, part, vec2(to));
        ink += float((word >> uint(d.x & 31)) & 1u) * share.x * share.y;
    }
    return ink;
}

void drawError(inout vec3 c, vec2 d, float aa, int error, bool lit)
{
    vec4 frame = ERROR_FRAMES[error];
    ivec3 text = ERROR_TEXTS[error];
    vec2 q = vec2(d.x, d.y - ERROR_TOP);
    float edge = max(abs(q.x) - frame.x, max(-q.y, q.y - frame.y));
    if (edge > 6.0)
        return;
    c += ERROR_LETTER * 0.22 * clamp(1.0 - abs(edge) / 6.0, 0.0, 1.0);
    c = mix(c, ERROR_DARK, fill(edge, aa) * 0.94);
    float bar = fill(max(edge, q.y - frame.z), aa);
    // The heading, or the text below it. The accents of the second line can reach the first one.
    vec2 at = vec2(q.x, q.y - (frame.z - float(ERROR_CAP) * ERROR_HEAD * frame.w) * 0.5) / (frame.w * ERROR_HEAD);
    bool heading = q.y < frame.z;
    float ink;
    if (heading)
        ink = errorLine(text.x, at);
    else
    {
        at = vec2(q.x, q.y - frame.z) / frame.w - vec2(0.0, ERROR_PAD);
        ink = errorLine(text.y, at);
        if (text.z >= 0)
            ink = max(ink, errorLine(text.z, at - vec2(0.0, ERROR_PITCH)));
    }
    if (lit)
        c = mix(c, ERROR_PATCH, bar);
    c = mix(c, heading && lit ? ERROR_DARK : ERROR_LETTER, ink);
    c = mix(c, ERROR_LETTER, fill(abs(edge + 1.2) - 1.2, aa));
}

// @after ivec2 gid =
    int told = int(running + 0.5);
    int beams = told & 3;
    int error = (told >> 2) & 15;
    // From here on the game's lines read this one.
    float running = float(beams);
// @after float behind =
            // The second beam is half a turn away: whichever passed last leaves its trail.
            if (beams == 2)
                behind = mod(behind, TAU * 0.5);
// @after float dist =
            if (beams == 2)
            {
                float otherAlong;
                float other = segmentDistance(p, vec2(MID), vec2(MID) - vec2(cos(sweep), sin(sweep)) * CLIP_R, otherAlong);
                along = other < dist ? otherAlong : along;
                dist = min(dist, other);
            }
// @before imageStore(
    if (error > 0)
        drawError(c, d, aa, error - 1, (told & 64) != 0);
