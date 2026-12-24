using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>只在请求接触面时展开截面。端环保留重复采样，避免合并接缝改变三角形编号。</summary>
internal static partial class ActionStructures
{
    // 坐标约定是先落到单精度的局部坐标，再按百万分之一格取整。
    private static float Snap(double x) => (float)(Floor((double)(float)x * 1000000d + .5d) / 1000000d);
    private static Vector3 SamplePoint(double x, double y, double z) => new(Snap(x), Snap(y), Snap(z));

    private static Vector3[] Grid(int rows, int columns, Func<int, int, Vector3> point)
    {
        var points = new Vector3[(rows + 1) * (columns + 1)];
        int write = 0;
        for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
                points[write++] = point(row, column);
        return points;
    }

    /// <summary>椭圆拱面有内外两层，周沿封口与正背面的绕序各自固定。</summary>
    private static Surface Plate(double width, double height, double front, double back, int rings, int sides)
    {
        int stride = sides + 1, count = (rings + 1) * stride;
        var vertices = new Vector3[2 * count];
        var faces = new List<int>(6 * sides * (2 * rings + 1));
        for (int face = 0; face < 2; face++)
        for (int row = 0; row <= rings; row++)
        for (int i = 0; i <= sides; i++)
        {
            double r = (double)row / rings, angle = i * (2 * PI / sides);
            int a = face * count + row * stride + i, b = a + stride;
            vertices[a] = SamplePoint(Cos(angle) * r * width, Sin(angle) * r * height,
                (face == 0 ? front : back) * (1 - .55 * r * r));
            if (i == sides || row == rings) continue;
            if (face == 0) faces.AddRange([a,b+1,a+1,a,b,b+1]);
            else faces.AddRange([a,a+1,b+1,a,b+1,b]);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = rings * stride + i, b = a + count;
            faces.AddRange([a,b,a+1,a+1,b,b+1]);
        }
        return new Surface(vertices, faces.ToArray());
    }

    /// <summary>沿一圈采样圆管，缩放后可立起作框、平置作轮。</summary>
    private static Vector3[] Hoop(double radius, double wire, int rows, int sides, double lift,
        double width = 1, double depth = 1, double thickness = 1, bool upright = false) =>
        Grid(rows, sides, (row, side) =>
        {
            double a = side * (2 * PI / sides), b = row * (2 * PI / rows), r = radius + wire * Cos(b);
            double x = (float)(r * Cos(a)) * width, y = (float)(r * Sin(a)) * depth, z = (float)(wire * Sin(b)) * thickness;
            return upright ? SamplePoint(x, -z, y + lift) : SamplePoint(x, y, (float)z + lift);
        });

    /// <summary>连续球冠可沿圆周均布。极点只生成一个有效朝向的三角面。</summary>
    private static Surface Globes(double radius, int rows, int sides, int count = 1, bool dome = false,
        bool reverse = false, Func<int, float, float, float, Vector3> place = null)
    {
        int stride = sides + 1;
        var vertices = new Vector3[count * (rows + 1) * stride];
        var triangles = new List<int>(6 * count * sides * rows);
        int cursor = 0;
        void Face(int a, int b, int c)
        {
            triangles.Add(reverse ? c : a);
            triangles.Add(b);
            triangles.Add(reverse ? a : c);
        }
        for (int k = 0; k < count; k++)
        for (int row = 0; row <= rows; row++)
        for (int i = 0; i <= sides; i++)
        {
            double a = 2 * PI * i / sides, b = PI * row / (dome ? 2 * rows : rows);
            float x = (float)(-radius * Cos(a) * Sin(b)), y = (float)(radius * Cos(b)), z = (float)(radius * Sin(a) * Sin(b));
            int p = cursor++;
            vertices[p] = place == null ? SamplePoint(x,y,z) : place(k,x,y,z);
            if (i == sides || row == rows) continue;
            if (row > 0) Face(p+1, p, p+stride+1);
            if (dome || row+1 < rows) Face(p,p+stride,p+stride+1);
        }
        return new Surface(vertices, triangles.ToArray());
    }

    private static Surface RadialKernel(int index) => Globes(.49,16,24,reverse:true,place:(_,x,y,z) =>
    {
        double a = index * PI / 2;
        x = (float)(x + .18);
        y = (float)(y * .57);
        return SamplePoint(x * Cos(a) - y * Sin(a), x * Sin(a) + y * Cos(a), (float)(z * 1.26) + .81);
    });

    private static Surface Inlays(int count, double orbit, double lift) => Globes(.029,8,12,count,place:(i,x,y,z) =>
    {
        double a = (i + .5) * 2 * PI / count;
        return SamplePoint(x + orbit * Cos(a), (float)(y * .55) - .049, z + lift + orbit * Sin(a));
    });

    /// <summary>共用轴向剖面。先计算半径和高度，再按极角加入局部起伏。</summary>
    private static Vector3[] Revolve(int sides, (double radius, double height)[] profile,
        Func<double,double,double,Vector3> shape = null) => Grid(sides, profile.Length - 1, (i,j) =>
    {
        double a = i * (2 * PI / sides);
        var (r,h) = profile[j];
        float x = (float)(r * Sin(a)), y = (float)(-r * Cos(a));
        return shape == null ? SamplePoint(x,y,h) : shape(x,y,(float)h);
    });

    private static double Smooth(double value, double low, double high)
    {
        double u = Max(0,Min(1,(value - low)/(high - low)));
        return u*u*(3 - 2*u);
    }

    private static Vector3[] Crest((double,double)[] profile, Func<double,double,double,double> wave) =>
        Revolve(96, profile, (x,y,z) => SamplePoint(x,y,z+wave(x == 0 && y == 0 ? PI/2 : Atan2(y,x),Sqrt(x*x+y*y),z)));

    private static Vector3[] Throat(bool inner)
    {
        (double radius, double height)[] shape = [( .003,0),(.105,.15),(.22,.54),(.35,1.06),(.50,1.64),
            (.65,2.28),(.76,2.94),(.74,3.40),(.52,3.74),(.29,4.02),(.003,4.2)];
        if (inner)
        {
            Array.Resize(ref shape,9);
            for (int i = 0; i < shape.Length; i++)
                shape[i] = (i == 8 ? .004 : shape[i].radius * .47, shape[i].height * .94);
        }
        return Revolve(32,shape,(x,y,z) =>
        {
            double turn = 1 + (inner ? .12 : .16) * Sin(Atan2(y,x)*4 - z*4) * Sin(z*.65);
            return SamplePoint(x * turn, y * turn * .91 + .075 * (1 - Cos(z*1.3)), z);
        });
    }

    private static Vector3[] HandleProfile(int wraps)
    {
        var section = new List<(double,double)> { (0,-.644),(.039,-.644),(.062,-.619),(.061,-.587) };
        for (int i = 0; i < wraps; i++)
        {
            double r = .060 - .001*i, h = -.556 + .073*i;
            section.Add((r,h)); section.Add((r+.004,h+.011));
            section.Add((r+.002,h+.024)); section.Add((r,h+.030));
        }
        section.AddRange([(.055,-.103),(.043,-.068),(0,-.068)]);
        return Revolve(20,section.ToArray(), (x,y,z) => SamplePoint(x*.89,y,z));
    }
}
