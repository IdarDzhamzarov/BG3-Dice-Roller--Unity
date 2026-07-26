using UnityEngine;

[System.Serializable]
public class DiceSide
{
    public Vector3 Center;
    public Vector3 Normal;
    public int Value;
}

/// <summary>
/// Компонент для определения выпавшей стороны игрального кубика.
/// Сравнивает нормали граней с направлением вверх в локальном пространстве.
/// </summary>
public class DiceSides : MonoBehaviour
{
    [SerializeField] public DiceSide[] Sides;

    const float k_exactMatchValue = 0.995f;

    public DiceSide GetDiceSide(int index) => Sides[index];

    public Quaternion GetWorldRotationFor(int index)
    {
        Vector3 worldNormalToMatch = transform.TransformDirection(GetDiceSide(index).Normal);
        return Quaternion.FromToRotation(worldNormalToMatch, Vector3.up) * transform.rotation;
    }

    /// <summary>
    /// Определяет выпавшее значение кубика.
    /// Находит грань, нормаль которой наиболее близка к направлению вверх.
    /// Если совпадение очень точное (>0.995) - немедленно возвращает значение.
    /// </summary>
    public int GetMatch()
    {
        int sideCount = Sides.Length;

        // Преобразуем направление вверх в локальные координаты кубика
        Vector3 localVectorToMatch = transform.InverseTransformDirection(Vector3.up);

        DiceSide closestSide = null;
        float closestDot = -1f;

        for (int i = 0; i < sideCount; i++)
        {
            DiceSide side = Sides[i];
            // Вычисляем скалярное произведение: чем ближе к 1, тем точнее совпадение
            float dot = Vector3.Dot(side.Normal, localVectorToMatch);

            if (closestSide == null || dot > closestDot)
            {
                closestSide = side;
                closestDot = dot;
            }

            // Если совпадение почти идеальное (погрешность 0.5%) - сразу возвращаем результат
            if (dot > k_exactMatchValue)
            {
                return side.Value;
            }
        }

        return closestSide?.Value ?? -1;
    }
}