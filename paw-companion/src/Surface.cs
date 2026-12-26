using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;

internal sealed partial class Cat
{
    const int Width=210,Height=198,X0=105,Y0=139;
    readonly int w,h,samples,radius,softD;
    readonly float[] depth;
    readonly byte[] parts;
    readonly int[] pixels,rim,integral;
    readonly Bitmap surface;
    int xMin,xMax,yMin,yMax;
    int dirtyX0,dirtyX1,dirtyY0,dirtyY1;

    public Cat(int density)
    {
        samples=density;w=Width*samples;h=Height*samples;
        depth=new float[w*h];parts=new byte[w*h];pixels=new int[w*h];integral=new int[w*h];
        surface=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        radius=(int)Math.Round(3.15*samples);
        softD=(int)Math.Round(2.05*samples);
        rim=new int[radius+1];
        for(int i=0;i<=radius;i++)rim[i]=(int)Math.Round(Math.Sqrt(radius*radius-i*i));
        dirtyX0=0;dirtyX1=-1;dirtyY0=0;dirtyY1=-1;
    }
    public void Dispose()
    {
        surface.Dispose();
        if(shadowBrush!=null){shadowBrush.Dispose();shadowBrush=null;}
    }
    unsafe void Clear()
    {
        if(dirtyX1>=dirtyX0 && dirtyY1>=dirtyY0)
        {
            int x0=Math.Max(0,dirtyX0), x1=Math.Min(w-1,dirtyX1);
            int y0=Math.Max(0,dirtyY0), y1=Math.Min(h-1,dirtyY1);
            int rowSpan=x1-x0+1;
            int byteSpan=rowSpan*4;
            fixed(byte* pParts=parts)
            fixed(int* pPix=pixels)
            {
                for(int y=y0;y<=y1;y++)
                {
                    int off=y*w+x0;
                    // Clear parts and pixels only within previous dirty bounding box!
                    byte* bp=pParts+off;
                    int* ip=pPix+off;
                    int n=rowSpan;
                    while(n>=8)
                    {
                        *(long*)bp=0; bp+=8;
                        ip[0]=0;ip[1]=0;ip[2]=0;ip[3]=0;ip[4]=0;ip[5]=0;ip[6]=0;ip[7]=0; ip+=8;
                        n-=8;
                    }
                    while(n-->0){*bp++=0;*ip++=0;}
                }
            }
            if(byteSpan<0)return;
        }
        xMin=w;yMin=h;xMax=yMax=0;
    }
    void Round(V center,double size,int part)
    {
        double y=center.Dot(Axes.Camera.up)-p.offset.y;
        if(y<size-.3 && part<Tail)
        {
            double fraction=Ease.Bound(y/size,.24,1);
            double r=size*Math.Pow(fraction,.26);
            Oval(center,Axes.Camera,r,size*fraction,r,part);
        }
        else Ball(center,(float)size,part);
    }

    // Intersect camera rays with an oriented ellipsoid. Precompute the
    // quadratic coefficients once per joint and keep only the nearest sample.
    void Oval(V center, Axes axes, double a, double b, double c, int part)
    {
        double ia=1/a, ib=1/b, ic=1/c;
        V u = axes.side * ia, v = axes.up * ib, q = axes.nose * ic;
        float xx = (float)(u.x * u.x + v.x * v.x + q.x * q.x);
        float yy = (float)(u.y * u.y + v.y * v.y + q.y * q.y);
        float zz = (float)(u.z * u.z + v.z * v.z + q.z * q.z);
        float izz = 1f / zz;
        float xy = (float)(u.x * u.y + v.x * v.y + q.x * q.y);
        float xz = (float)(u.x * u.z + v.x * v.z + q.x * q.z);
        float yz = (float)(u.y * u.z + v.y * v.z + q.y * q.z);
        Span(center, (float)Math.Max(a, Math.Max(b, c)), part,
            xx - xz * xz * izz, yy - yz * yz * izz, 2 * (xy - xz * yz * izz), -xz * izz, -yz * izz, izz);
    }
    void Ball(V center, float size, int part)
    {
        float k = size * size;
        Span(center, size, part, 1f / k, 1f / k, 0, 0, 0, k);
    }
    unsafe void Span(V center, float r, int part, float xx, float yy, float xy, float zx, float zy, float zz)
    {
        float cx = (float)((center.x + X0) * samples - .5f), cy = (float)((center.y + Y0) * samples - .5f);
        int x0 = Math.Max(radius + 1, (int)(cx - r * samples)), x1 = Math.Min(w - radius - 2, (int)(cx + r * samples));
        int y0 = Math.Max(radius + 1, (int)(cy - r * samples)), y1 = Math.Min(h - radius - 2, (int)(cy + r * samples));
        if (x0 > x1 || y0 > y1) return;
        if (x0 < xMin) xMin = x0;
        if (x1 > xMax) xMax = x1;
        if (y0 < yMin) yMin = y0;
        if (y1 > yMax) yMax = y1;

        float k = 1f / samples;
        float rZ = (float)Math.Sqrt(zz);
        float cz = (float)center.z;
        float inv2xx = 0.5f / xx;
        float fourXX = 4f * xx;
        byte bPart = (byte)part;
        bool mayFuse = part == Trunk || (part >= Leg && part < Tip);

        fixed (byte* pParts = parts)
        fixed (float* pDepth = depth)
        {
            if (!mayFuse)
            {
                // Fast path (~70% of spheres): analytical exact ellipse X-chord + early Z-cull before Sqrt!
                for (int y = y0; y <= y1; y++)
                {
                    float dy = (y - cy) * k;
                    float line = 1f - yy * dy * dy;
                    float skew = dy * xy;
                    float disc = skew * skew + fourXX * line;
                    if (disc <= 0f) continue;
                    float half = (float)Math.Sqrt(disc) * inv2xx;
                    float mid = -skew * inv2xx;
                    int rx0 = (int)Math.Ceiling(cx + (mid - half) * samples);
                    int rx1 = (int)Math.Floor(cx + (mid + half) * samples);
                    if (rx0 < x0) rx0 = x0;
                    if (rx1 > x1) rx1 = x1;
                    if (rx0 > rx1) continue;

                    float z0 = cz + dy * zy;
                    int row = y * w;
                    byte* bp = pParts + row + rx0;
                    float* dp = pDepth + row + rx0;
                    float dx = (rx0 - cx) * k;
                    for (int x = rx0; x <= rx1; x++, dx += k, bp++, dp++)
                    {
                        float inside = line - dx * (xx * dx + skew);
                        if (inside <= 0f) continue;
                        float zBase = z0 + dx * zx;
                        byte old = *bp;
                        if (old != 0 && zBase + rZ <= *dp) continue;
                        float z = zBase + (float)Math.Sqrt(inside * zz);
                        if (old != 0 && z <= *dp) continue;
                        *bp = bPart;
                        *dp = z;
                    }
                }
            }
            else
            {
                // Limb-socket smooth-max fusion path with exact analytical X-chord!
                const float fuseK = 7.2f;
                const float invFuseK = 1f / fuseK;
                bool isTrunk = part == Trunk;
                for (int y = y0; y <= y1; y++)
                {
                    float dy = (y - cy) * k;
                    float line = 1f - yy * dy * dy;
                    float skew = dy * xy;
                    float disc = skew * skew + fourXX * line;
                    if (disc <= 0f) continue;
                    float half = (float)Math.Sqrt(disc) * inv2xx;
                    float mid = -skew * inv2xx;
                    int rx0 = (int)Math.Ceiling(cx + (mid - half) * samples);
                    int rx1 = (int)Math.Floor(cx + (mid + half) * samples);
                    if (rx0 < x0) rx0 = x0;
                    if (rx1 > x1) rx1 = x1;
                    if (rx0 > rx1) continue;

                    float z0 = cz + dy * zy;
                    int row = y * w;
                    byte* bp = pParts + row + rx0;
                    float* dp = pDepth + row + rx0;
                    float dx = (rx0 - cx) * k;
                    for (int x = rx0; x <= rx1; x++, dx += k, bp++, dp++)
                    {
                        float inside = line - dx * (xx * dx + skew);
                        if (inside <= 0f) continue;
                        float zBase = z0 + dx * zx;
                        byte old = *bp;
                        if (old != 0)
                        {
                            float zOld = *dp;
                            bool fuse = isTrunk ? (old >= Leg && old < Tip) : (old == Trunk);
                            if (zBase + rZ <= (fuse ? zOld - fuseK : zOld)) continue;
                            float z = zBase + (float)Math.Sqrt(inside * zz);
                            if (fuse)
                            {
                                float diff = z - zOld;
                                float adiff = diff < 0 ? -diff : diff;
                                if (adiff < fuseK)
                                {
                                    float f = (fuseK - adiff) * invFuseK;
                                    *dp = (diff > 0 ? z : zOld) + f * f * (fuseK * .25f);
                                    if (diff > 0) *bp = bPart;
                                    continue;
                                }
                            }
                            if (z <= zOld) continue;
                            *bp = bPart;
                            *dp = z;
                        }
                        else
                        {
                            *bp = bPart;
                            *dp = zBase + (float)Math.Sqrt(inside * zz);
                        }
                    }
                }
            }
        }
    }

    static unsafe void StampSoftEllipse(int* dstBase, int side, float cx, float cy, float rx, float ry, int maxAlpha)
    {
        if (rx < 1f || ry < 1f || maxAlpha <= 0) return;
        int x0 = Math.Max(0, (int)Math.Floor(cx - rx));
        int x1 = Math.Min(side - 1, (int)Math.Ceiling(cx + rx));
        int y0 = Math.Max(0, (int)Math.Floor(cy - ry));
        int y1 = Math.Min(side - 1, (int)Math.Ceiling(cy + ry));
        if (x0 > x1 || y0 > y1) return;
        float invRx2 = 1f / (rx * rx), invRy2 = 1f / (ry * ry);
        for (int y = y0; y <= y1; y++)
        {
            float dy = (y + 0.5f) - cy;
            float dy2 = dy * dy * invRy2;
            if (dy2 >= 1f) continue;
            float maxDx = rx * (float)Math.Sqrt(1f - dy2);
            int rx0 = Math.Max(x0, (int)Math.Floor(cx - maxDx));
            int rx1 = Math.Min(x1, (int)Math.Ceiling(cx + maxDx));
            int* dst = dstBase + y * side + rx0;
            for (int x = rx0; x <= rx1; x++, dst++)
            {
                float dx = (x + 0.5f) - cx;
                float r2 = dx * dx * invRx2 + dy2;
                if (r2 >= 1f) continue;
                float fall = 1f - r2;
                int sa = (int)(maxAlpha * fall * fall + 0.5f);
                if (sa <= 0) continue;
                // Premultiplied shadow ink (RGB 45, 32, 31)
                int sr = (45 * sa + 127) / 255;
                int sg = (32 * sa + 127) / 255;
                int sb = (31 * sa + 127) / 255;
                int bg = *dst;
                if (bg == 0)
                {
                    *dst = (sa << 24) | (sr << 16) | (sg << 8) | sb;
                }
                else
                {
                    int isa = 255 - sa;
                    int da = sa + ((((bg >> 24) & 255) * isa + 127) / 255);
                    int dr = sr + ((((bg >> 16) & 255) * isa + 127) / 255);
                    int dg = sg + ((((bg >> 8) & 255) * isa + 127) / 255);
                    int db = sb + (((bg & 255) * isa + 127) / 255);
                    if (da > 255) da = 255; if (dr > 255) dr = 255; if (dg > 255) dg = 255; if (db > 255) db = 255;
                    *dst = (da << 24) | (dr << 16) | (dg << 8) | db;
                }
            }
        }
    }

    unsafe void ShadowDirect(int* pDstBase, int side, float drawX, float drawY, float unit)
    {
        V a = hips, b = chest;
        double l = a.Dot(Axes.Camera.up), r = b.Dot(Axes.Camera.up);
        float x1 = (float)(a.x + l * .23), y1 = (float)(Axes.Below * (a.Dot(Axes.Camera.nose) + l * .08));
        float x2 = (float)(b.x + r * .23), y2 = (float)(Axes.Below * (b.Dot(Axes.Camera.nose) + r * .08));
        double alt = Math.Max(0, Math.Min(l, r) - 22);
        double shrink = 1.0 / (1.0 + alt * .012);
        int bodyAlpha = Math.Max(6, (int)Math.Round(32 * shrink * shrink));
        float cx = drawX + (x1 + x2) * .5f * unit;
        float cy = drawY + (y1 + y2) * .5f * unit;
        float rx = (Math.Abs(x1 - x2) * .5f + (float)(28 * shrink)) * unit;
        float ry = (Math.Abs(y1 - y2) * .5f + (float)(10.8 * shrink)) * unit;
        StampSoftEllipse(pDstBase, side, cx, cy, rx, ry, bodyAlpha);
        // The head casts a soft separate lobe. Keep it on the ground while
        // the ears, muzzle and paws bob above it.
        double hh = head.Dot(Axes.Camera.up);
        float hx = drawX + (float)(head.x + hh * .20) * unit;
        float hy = drawY + (float)(Axes.Below * (head.Dot(Axes.Camera.nose) + hh * .08)) * unit;
        StampSoftEllipse(pDstBase, side, hx, hy, 24 * unit, 10 * unit,
            (int)(21 * Ease.Ramp(hh, 110, 17)));

        for (int k = 0; k < 4; k++)
        {
            V foot = pawCenters[k];
            double height = foot.Dot(Axes.Camera.up);
            if (height > 25) continue;
            double contact = Ease.Ramp(height, 25, 4);
            int footAlpha = (int)(46 * contact);
            float fx = drawX + (float)foot.x * unit;
            float fy = drawY + (float)(Axes.Below * foot.Dot(Axes.Camera.nose)) * unit;
            float radius = (float)(15 - 3 * contact) * unit;
            StampSoftEllipse(pDstBase, side, fx, fy, radius, radius * .44f, footAlpha);
        }
        if (yarnRadius > 2)
        {
            float yx = drawX + (float)yarnPos.x * unit;
            float yy = drawY + (float)(Axes.Below * yarnPos.Dot(Axes.Camera.nose)) * unit;
            float ys = (float)(yarnRadius * 1.25) * unit;
            StampSoftEllipse(pDstBase, side, yx, yy, ys, ys * .38f, 20);
        }
    }

    // Coverage of a desktop pixel in supersampled model space. For the
    // smallest cursor one display pixel spans almost three source samples.
    // Integrating their actual overlap keeps fine whiskers and glints from
    // winking out during slow motion. At magnification this becomes bilinear.
    struct Footprint
    {
        public int first;
        public uint a,b,c,d;
        public Footprint(double center,double width)
        {
            first=(int)Math.Floor(center)-1;
            double left=center-first-.5*width, k=256/width;
            uint ab=(uint)Ease.Bound((1.5-left)*k+.5,0,256);
            uint abc=(uint)Ease.Bound((2.5-left)*k+.5,0,256);
            a=(uint)Ease.Bound((.5-left)*k+.5,0,256);
            b=ab-a;c=abc-ab;d=256-abc;
        }
        const ulong Mask=0x00ff00ff00ff00ffUL, Half=0x0080008000800080UL;
        static ulong Channels(uint color)
        {
            return ((ulong)color|((ulong)color<<24))&Mask;
        }
        public unsafe ulong Row(uint* src)
        {
            uint* p=src+first;
            ulong sum=Channels(p[1])*b+Channels(p[2])*c;
            if(a!=0)sum+=Channels(p[0])*a;
            if(d!=0)sum+=Channels(p[3])*d;
            return ((sum+Half)>>8)&Mask;
        }
        public unsafe int Sample(uint* src,int stride,Footprint x)
        {
            ulong sum=x.Row(src+stride)*b+x.Row(src+stride*2)*c;
            if(a!=0)sum+=x.Row(src)*a;
            if(d!=0)sum+=x.Row(src+stride*3)*d;
            ulong color=((sum+Half)>>8)&Mask;
            return unchecked((int)(color|(color>>24)));
        }
    }

    // Direct zero-copy desktop path: renders soft shadow + supersampled 3D surface directly
    // into DesktopCat's premultiplied ARGB DIBSection with ZERO GDI+ calls on normal frames!
    public unsafe void DrawDirect(IntPtr dibPixels, int side, Graphics g, float drawX, float drawY, float unit, int id, Posture pose, double clock)
    {
        p = pose;
        coat = id; beat = clock;
        Clear();
        Solve();
        Palette();
        Build();

        // Direct pure-unsafe soft contact shadow (zero GDI+ overhead!)
        ShadowDirect((int*)dibPixels, side, drawX, drawY, unit);

        if (xMin <= xMax && yMin <= yMax)
        {
            Soften();
            Outline(border);
            int pad = radius + softD + 2;
            dirtyX0 = xMin - pad; dirtyX1 = xMax + pad;
            dirtyY0 = yMin - pad; dirtyY1 = yMax + pad;

            float k = 1f / samples;
            int gap = Math.Max(1, (int)Math.Round(.6 * samples));
            int gapW = gap * w;
            float nz = 2f * k;
            int spanY = yMax - yMin + 1;
            int area = spanY * (xMax - xMin + 1);
            if (area >= 9000 && Environment.ProcessorCount >= 4)
            {
                int chunks = Math.Min(4, spanY / 12);
                int step = (spanY + chunks - 1) / chunks;
                Parallel.For(0, chunks, c =>
                {
                    int ys = yMin + c * step;
                    int ye = Math.Min(yMax, ys + step - 1);
                    if (ys <= ye) PaintRows(ys, ye, gap, gapW, k, nz);
                });
            }
            else
            {
                PaintRows(yMin, yMax, gap, gapW, k, nz);
            }

            // Resolve coverage in premultiplied alpha before compositing the shadow.
            int sxMin = Math.Max(0, xMin - radius - 2);
            int syMin = Math.Max(0, yMin - radius - 2);
            int sxMax = Math.Min(w - 2, xMax + radius + 2);
            int syMax = Math.Min(h - 2, yMax + radius + 2);

            float scaleToScreen = unit / samples;
            int dx0 = Math.Max(0, (int)Math.Floor(drawX + (sxMin - X0 * samples) * scaleToScreen));
            int dy0 = Math.Max(0, (int)Math.Floor(drawY + (syMin - Y0 * samples) * scaleToScreen));
            int dx1 = Math.Min(side - 1, (int)Math.Ceiling(drawX + (sxMax - X0 * samples) * scaleToScreen));
            int dy1 = Math.Min(side - 1, (int)Math.Ceiling(drawY + (syMax - Y0 * samples) * scaleToScreen));

            if (dx0 <= dx1 && dy0 <= dy1)
            {
                double invScale = samples / (double)unit;
                double baseSx=(dx0+.5-drawX)*invScale+X0*samples-.5;
                double baseSy=(dy0+.5-drawY)*invScale+Y0*samples-.5;
                double width=Ease.Bound(invScale,1,3);
                int count=dx1-dx0+1;
                Footprint* columns=stackalloc Footprint[count];
                for(int j=0;j<count;j++)
                    columns[j]=new Footprint(baseSx+j*invScale,width);

                fixed(int* pSrc=pixels)
                {
                    for(int dy=dy0;dy<=dy1;dy++)
                    {
                        var row=new Footprint(baseSy+(dy-dy0)*invScale,width);
                        if(row.first<0||row.first>h-4)continue;
                        uint* src=(uint*)pSrc+row.first*w;
                        int* dst=(int*)dibPixels+dy*side+dx0;
                        for(int j=0;j<count;j++,dst++)
                        {
                            if(columns[j].first<0||columns[j].first>w-4)continue;
                            int color=row.Sample(src,w,columns[j]);
                            int sa=(int)((uint)color>>24);
                            if(sa==0)continue;
                            int sr=(color>>16)&255,sg=(color>>8)&255,sb=color&255;
                            if (sa >= 255)
                            {
                                *dst = unchecked((int)0xff000000) | (sr << 16) | (sg << 8) | sb;
                            }
                            else
                            {
                                int bg = *dst;
                                if (bg == 0)
                                {
                                    *dst = (sa << 24) | (sr << 16) | (sg << 8) | sb;
                                }
                                else
                                {
                                    int isa = 255 - sa;
                                    int da = sa + ((((bg >> 24) & 255) * isa + 127) / 255);
                                    int dr = sr + ((((bg >> 16) & 255) * isa + 127) / 255);
                                    int dg = sg + ((((bg >> 8) & 255) * isa + 127) / 255);
                                    int db = sb + (((bg & 255) * isa + 127) / 255);
                                    if (da > 255) da = 255; if (dr > 255) dr = 255; if (dg > 255) dg = 255; if (db > 255) db = 255;
                                    *dst = (da << 24) | (dr << 16) | (dg << 8) | db;
                                }
                            }
                        }
                    }
                }
            }
        }
        bool hasAccents = p.slapL > .02 || p.slapR > .02 || p.spinner > .02 || p.snooze > .02 ||
            p.hearts > .02 || p.stars > .02 || p.call > .02 || yarnRadius >= 3;
        if (hasAccents)
        {
            g.ResetTransform();
            g.TranslateTransform(drawX, drawY);
            g.ScaleTransform(unit, unit);
            Accents(g);
        }
    }

    // Grow the union of all parts once using fast branch-free horizontal runs.
    unsafe void Outline(int color)
    {
        fixed (byte* pParts = parts)
        fixed (int* pPix = pixels)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                int row = y * w;
                byte* pr = pParts + row;
                for (int x = xMin; x <= xMax;)
                {
                    if (pr[x] == 0) { x++; continue; }
                    int lo = x;
                    while (x <= xMax && pr[x] != 0) x++;
                    for (int j = -radius; j <= radius; j++)
                    {
                        int d = rim[j < 0 ? -j : j];
                        int* dst = pPix + row + j * w + lo - d;
                        int* end = pPix + row + j * w + x + d;
                        while (dst < end) *dst++ = color;
                    }
                }
            }
        }
    }

    // Round the union (in particular ears, cheeks and folded legs) at model
    // scale. Filter the coverage only, never blur a marking into another part.
    unsafe void Soften()
    {
        int d = softD;
        int left = xMin - d - 1, right = xMax + d, top = yMin - d - 1, bottom = yMax + d;
        int fullArea = (2 * d + 1) * (2 * d + 1);
        int low = (int)(.472 * fullArea), up = w * (d + 1), down = w * d;

        fixed (byte* pParts = parts)
        fixed (float* pDepth = depth)
        fixed (int* pInt = integral)
        {
            int* topRow = pInt + top * w + left;
            for (int c = right - left + 1; c > 0; c--) *topRow++ = 0;
            for (int y = top + 1; y <= bottom; y++)
            {
                int sum = 0;
                int rowOff = y * w;
                int* cur = pInt + rowOff + left;
                int* prev = cur - w;
                byte* bp = pParts + rowOff + left + 1;
                *cur++ = 0;
                prev++;
                for (int x = left + 1; x <= right; x++, cur++, prev++, bp++)
                {
                    if (*bp != 0) sum++;
                    *cur = sum + *prev;
                }
            }
            for (int y = yMin; y <= yMax; y++)
            {
                int row = y * w;
                for (int x = xMin, i = row + xMin; x <= xMax; x++, i++)
                {
                    int score = pInt[i + down + d] - pInt[i + down - d - 1] - pInt[i - up + d] + pInt[i - up - d - 1];
                    if (score == fullArea && pParts[i] != 0) continue;
                    if (score < low) { pParts[i] = 0; continue; }
                    if (pParts[i] != 0) continue;
                    for (int n = 1; n <= d; n++)
                    {
                        int j = pParts[i + n] != 0 ? i + n
                              : pParts[i + w * n] != 0 ? i + w * n
                              : pParts[i - n] != 0 ? i - n
                              : i - w * n;
                        if (pParts[j] == 0) continue;
                        pParts[i] = pParts[j];
                        pDepth[i] = pDepth[j];
                        break;
                    }
                }
            }
        }
    }

    static double CreaseWeightFast(byte i, byte j, float dz)
    {
        if (j == 0 || i == j || j == Ear || i == Ear || (i >= Tail && j >= Tail)) return 0;
        if (i >= Leg && i < Tail && j >= Leg && j < Tail && ((i - Leg) & 3) == ((j - Leg) & 3)) return 0;
        if (i == Yarn || j == Yarn) return Ease.Ramp(dz, 1.8, 4.6) * .88;
        if (i >= Leg && i < Tip && j == Trunk) return Ease.Ramp(dz, 11.5, 16.5) * .62;
        if (i >= Tip && i < Tail && j == Trunk) return Ease.Ramp(dz, 8.5, 13.0) * .75;
        return Ease.Ramp(dz, 4.2, 7.2) * .88;
    }

    unsafe void PaintRows(int yStart, int yEnd, int gap, int gapW, float k, float nz)
    {
        fixed (byte* pParts = parts)
        fixed (float* pDepth = depth)
        fixed (int* pPix = pixels)
        {
            for (int row = yStart; row <= yEnd; row++)
            {
                double qy = (row + .5) * k - Y0;
                int rowOff = row * w;
                byte* bp = pParts + rowOff + xMin;
                float* dp = pDepth + rowOff + xMin;
                int* ip = pPix + rowOff + xMin;
                double qx = (xMin + .5) * k - X0;
                for (int x = xMin; x <= xMax; x++, qx += k, bp++, dp++, ip++)
                {
                    byte id = *bp;
                    if (id == 0) continue;
                    float zc = *dp;
                    float zl = (bp[-1] != 0 && Math.Abs(dp[-1] - zc) < 4.5f) ? dp[-1] : zc;
                    float zr = (bp[1] != 0 && Math.Abs(dp[1] - zc) < 4.5f) ? dp[1] : zc;
                    float zu = (bp[-w] != 0 && Math.Abs(dp[-w] - zc) < 4.5f) ? dp[-w] : zc;
                    float zd = (bp[w] != 0 && Math.Abs(dp[w] - zc) < 4.5f) ? dp[w] : zc;
                    float dzx = zr - zl, dzy = zd - zu;
                    float inv = 1f / (float)Math.Sqrt(dzx * dzx + dzy * dzy + nz * nz);
                    double shade = (.24f * dzx + .62f * dzy + .74f * nz) * inv - .58;
                    int color = Pigment(qx, qy, zc, id, shade);
                    if (id != Trunk && id != Ear)
                    {
                        byte n1 = bp[gap], n2 = bp[-gap], n3 = bp[gapW], n4 = bp[-gapW];
                        if (n1 != id || n2 != id || n3 != id || n4 != id)
                        {
                            double cw = 0, t;
                            if (n1 != id) { t = CreaseWeightFast(id, n1, zc - dp[gap]); if (t > cw) cw = t; }
                            if (n2 != id) { t = CreaseWeightFast(id, n2, zc - dp[-gap]); if (t > cw) cw = t; }
                            if (n3 != id) { t = CreaseWeightFast(id, n3, zc - dp[gapW]); if (t > cw) cw = t; }
                            if (n4 != id) { t = CreaseWeightFast(id, n4, zc - dp[-gapW]); if (t > cw) cw = t; }
                            if (cw > .02) color = Blend(color, seam, cw);
                        }
                    }
                    *ip = color;
                }
            }
        }
    }

    unsafe void Paint(Graphics g)
    {
        if (xMin > xMax || yMin > yMax) return;
        Soften();
        Outline(border);
        int pad = radius + softD + 2;
        dirtyX0 = xMin - pad; dirtyX1 = xMax + pad;
        dirtyY0 = yMin - pad; dirtyY1 = yMax + pad;

        float k = 1f / samples;
        int gap = Math.Max(1, (int)Math.Round(.6 * samples));
        int gapW = gap * w;
        float nz = 2f * k;

        int spanY = yMax - yMin + 1;
        int area = spanY * (xMax - xMin + 1);
        if (area >= 24000 && Environment.ProcessorCount >= 4)
        {
            int chunks = Math.Min(4, spanY / 16);
            int step = (spanY + chunks - 1) / chunks;
            Parallel.For(0, chunks, c =>
            {
                int ys = yMin + c * step;
                int ye = Math.Min(yMax, ys + step - 1);
                if (ys <= ye) PaintRows(ys, ye, gap, gapW, k, nz);
            });
        }
        else
        {
            PaintRows(yMin, yMax, gap, gapW, k, nz);
        }

        // Snap tight dirty-rect to exact model-unit multiples of samples for bit-accurate DrawImage mapping!
        int left = Math.Max(0, (xMin - radius - 2) / samples);
        int top = Math.Max(0, (yMin - radius - 2) / samples);
        int right = Math.Min(Width, (xMax + radius + 2 + samples) / samples);
        int bottom = Math.Min(Height, (yMax + radius + 2 + samples) / samples);
        int lx = left * samples, ly = top * samples;
        int bw = (right - left) * samples, bh = (bottom - top) * samples;
        if (bw <= 0 || bh <= 0) return;

        // Studio scales the crop with a bicubic filter. Its taps extend past
        // the source rectangle, so refresh the transparent border as well.
        // Otherwise a shrinking pose can pick up pieces of the previous tail.
        var lockRect = new Rectangle(lx, ly, bw, bh);
        int guard = 2 * samples + 2;
        lockRect.Inflate(guard, guard);
        lockRect.Intersect(new Rectangle(0, 0, w, h));
        var map = surface.LockBits(lockRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            fixed (int* pSrc = pixels)
            {
                byte* dstBase = (byte*)map.Scan0;
                int stride = map.Stride;
                for (int y = 0; y < lockRect.Height; y++)
                {
                    int* srcRow = pSrc + (lockRect.Y + y) * w + lockRect.X;
                    int* dstRow = (int*)(dstBase + y * stride);
                    int n = lockRect.Width;
                    while (n >= 4)
                    {
                        dstRow[0] = srcRow[0]; dstRow[1] = srcRow[1];
                        dstRow[2] = srcRow[2]; dstRow[3] = srcRow[3];
                        dstRow += 4; srcRow += 4; n -= 4;
                    }
                    while (n-- > 0) *dstRow++ = *srcRow++;
                }
            }
        }
        finally { surface.UnlockBits(map); }

        g.DrawImage(surface,
            new RectangleF(left - X0, top - Y0, right - left, bottom - top),
            new RectangleF(lx, ly, bw, bh),
            GraphicsUnit.Pixel);
    }
}
