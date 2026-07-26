using UnityEngine;
using DG.Tweening;
using TMPro;

/// <summary>
/// Компонент для кнопки модификатора результата броска.
/// Появляется после не-критического броска и позволяет добавить бонус к результату.
/// </summary>
public class ModifierButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DiceRoller diceRoller;
    [SerializeField] private GameObject buttonObject;
    [SerializeField] private TextMeshProUGUI plusOneText;

    [Header("Modifier Settings")]
    [SerializeField] private int modifierValue = 1;

    [Header("Animation Settings")]
    [SerializeField] private float plusOneAppearDuration = 0.4f;
    [SerializeField] private float plusOneDisappearDelay = 0.8f;

    private bool isWaitingForModifier = false;

    private void Start()
    {
        if (diceRoller == null)
            diceRoller = FindAnyObjectByType<DiceRoller>();

        if (diceRoller != null)
            diceRoller.OnRollCompleted += OnRollCompletedHandler;

        if (buttonObject) buttonObject.SetActive(false);
        if (plusOneText) plusOneText.gameObject.SetActive(false);
    }

    /// <summary>
    /// Обработчик завершения броска. Показывает кнопку только для не-критических результатов.
    /// При критических результатах (20 или 1) кнопка не нужна - результат уже финальный.
    /// </summary>
    private void OnRollCompletedHandler(int rollResult, bool isCritical)
    {
        isWaitingForModifier = false;

        if (isCritical)
        {
            if (buttonObject) buttonObject.SetActive(false);
            return;
        }

        if (buttonObject) buttonObject.SetActive(true);
        isWaitingForModifier = true;
        if (plusOneText) plusOneText.gameObject.SetActive(false);
    }

    /// <summary>
    /// Вызывается при нажатии кнопки.
    /// Применяет модификатор к результату броска и запускает анимацию.
    /// </summary>
    public void OnModifierButtonClick()
    {
        if (!isWaitingForModifier || diceRoller == null) return;

        diceRoller.ApplyModifier(modifierValue);

        if (buttonObject) buttonObject.SetActive(false);
        isWaitingForModifier = false;

        ShowPlusOneAnimation();
    }

    /// <summary>
    /// Анимация появления текста "+X" рядом с числом.
    /// Появляется с эффектом выскакивания, затем исчезает.
    /// </summary>
    private void ShowPlusOneAnimation()
    {
        if (plusOneText == null) return;

        plusOneText.text = (modifierValue >= 0 ? "+" : "") + modifierValue.ToString();
        plusOneText.gameObject.SetActive(true);
        plusOneText.transform.localScale = Vector3.zero;

        Sequence seq = DOTween.Sequence();
        seq.Append(plusOneText.transform.DOScale(1.2f, plusOneAppearDuration).SetEase(Ease.OutBack));
        seq.Append(plusOneText.transform.DOScale(1f, 0.1f));
        seq.AppendInterval(plusOneDisappearDelay);
        seq.Append(plusOneText.transform.DOScale(0f, 0.3f).SetEase(Ease.InBack))
           .OnComplete(() => plusOneText.gameObject.SetActive(false));
        seq.Play();
    }

    private void OnDestroy()
    {
        if (diceRoller != null)
            diceRoller.OnRollCompleted -= OnRollCompletedHandler;
    }
}