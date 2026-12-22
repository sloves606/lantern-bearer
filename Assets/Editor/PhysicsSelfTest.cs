using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Техническая проверка управления: короткий прыжок и видимые края платформ.
public static class PhysicsSelfTest
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static FieldInfo posField, velField, groundField, jumpBufferField;
    static MethodInfo resetMethod, stepMethod;

    static T Get<T>(Game game, FieldInfo field) => (T)field.GetValue(game);
    static void Set(Game game, FieldInfo field, object value) => field.SetValue(game, value);

    public static void Run()
    {
        GameObject go = null;
        try
        {
            Type type = typeof(Game);
            posField = type.GetField("pos", Private);
            velField = type.GetField("vel", Private);
            groundField = type.GetField("onGround", Private);
            jumpBufferField = type.GetField("jumpBufferT", Private);
            resetMethod = type.GetMethod("ResetGame", Private);
            stepMethod = type.GetMethod("Step", Private);
            FieldInfo uiPhase = type.GetField("uiPhase", Private);
            FieldInfo plats = type.GetField("plats", Private);

            go = new GameObject("PhysicsSelfTest");
            Game game = go.AddComponent<Game>();
            type.GetMethod("Awake", Private).Invoke(game, null);
            uiPhase.SetValue(game, 2);

            resetMethod.Invoke(game, null);
            jumpBufferField.SetValue(game, 0.12f); // один кадр нажатия, без удержания
            float startY = Get<Vector2>(game, posField).y;
            float maxY = startY;
            for (int i = 0; i < 120; i++)
            {
                stepMethod.Invoke(game, new object[] { 1f / 60f });
                maxY = Mathf.Max(maxY, Get<Vector2>(game, posField).y);
            }
            float jumpHeight = maxY - startY;
            // Semi-implicit Euler: теоретический максимум ниже непрерывной формулы на JUMP_V * dt / 2.
            float expectedHeight = 876f * 876f / (2f * 3060f) - 876f * (1f / 60f) / 2f;
            Require(Mathf.Abs(jumpHeight - expectedHeight) < 0.1f,
                "короткое нажатие даёт полный прыжок", "высота=" + jumpHeight.ToString("F2") +
                ", ожидалось=" + expectedHeight.ToString("F2"));
            Debug.Log("PHYSICS_JUMP_HEIGHT=" + jumpHeight.ToString("F2"));

            object firstPlatform = ((System.Collections.IList)plats.GetValue(game))[0];
            Type platformType = firstPlatform.GetType();
            float px = (float)platformType.GetField("x").GetValue(firstPlatform);
            float py = (float)platformType.GetField("y").GetValue(firstPlatform);
            float pw = (float)platformType.GetField("w").GetValue(firstPlatform);

            TestLanding(game, px - 20f, py, true, "левая видимая кромка удерживает героя");
            TestLanding(game, px + pw + 20f, py, true, "правая видимая кромка удерживает героя");
            TestLanding(game, px + pw + 25f, py, false, "за пределами стоп невидимой опоры нет");

            Debug.Log("PHYSICS_TEST_RESULT=Succeeded");
            UnityEngine.Object.DestroyImmediate(go);
            go = null;
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("PHYSICS_TEST_RESULT=Failed\n" + e);
            EditorApplication.Exit(1);
            return;
        }
        finally
        {
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static void TestLanding(Game game, float x, float y, bool expected, string name)
    {
        resetMethod.Invoke(game, null);
        Set(game, posField, new Vector2(x, y + 1f)); // за один шаг герой обязан пересечь верх платформы
        Set(game, velField, new Vector2(0f, -120f));
        Set(game, groundField, false);
        stepMethod.Invoke(game, new object[] { 1f / 60f });
        bool grounded = Get<bool>(game, groundField);
        Vector2 actualPos = Get<Vector2>(game, posField);
        Require(grounded == expected, name, "заданный x=" + x + ", фактическая позиция=" + actualPos +
            ", скорость=" + Get<Vector2>(game, velField) + ", onGround=" + grounded);
    }

    static void Require(bool condition, string name, string detail)
    {
        if (!condition) throw new Exception("FAIL: " + name + " (" + detail + ")");
        Debug.Log("PASS: " + name + " (" + detail + ")");
    }
}
