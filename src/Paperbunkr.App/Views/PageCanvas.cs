using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class PageCanvas : Control
{
    private const double KeyPanStep = 40;
    private const double WheelZoomStep = 0.2;
    private const double MinFlickDistance = 60;
    private const double MaxFlickDurationMs = 400;
    private const double WheelScrollStepPixels = 80;
    private const double PageJumpFraction = 0.9;

    public static readonly StyledProperty<Bitmap?> PageProperty =
        AvaloniaProperty.Register<PageCanvas, Bitmap?>(nameof(Page));

    public static readonly StyledProperty<Bitmap?> SecondaryPageProperty =
        AvaloniaProperty.Register<PageCanvas, Bitmap?>(nameof(SecondaryPage));

    public static readonly StyledProperty<ICommand?> LeftCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(LeftCommand));

    public static readonly StyledProperty<ICommand?> RightCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(RightCommand));

    public static readonly StyledProperty<ICommand?> FullscreenToggleCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(FullscreenToggleCommand));

    public static readonly StyledProperty<ICommand?> ToggleChromeCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ToggleChromeCommand));

    public static readonly StyledProperty<ICommand?> SetFitModeCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(SetFitModeCommand));

    public static readonly StyledProperty<ICommand?> RotateClockwiseCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(RotateClockwiseCommand));

    public static readonly StyledProperty<ICommand?> RotateCounterClockwiseCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(RotateCounterClockwiseCommand));

    public static readonly StyledProperty<ICommand?> PreviousBookmarkCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(PreviousBookmarkCommand));

    public static readonly StyledProperty<ICommand?> NextBookmarkCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(NextBookmarkCommand));

    public static readonly StyledProperty<ICommand?> JumpBackCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(JumpBackCommand));

    public static readonly StyledProperty<ICommand?> ReportBadPageCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ReportBadPageCommand));

    public static readonly StyledProperty<ICommand?> ZoomInCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ZoomInCommand));

    public static readonly StyledProperty<ICommand?> ZoomOutCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ZoomOutCommand));

    public static readonly StyledProperty<bool> HighQualityDisplayProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(HighQualityDisplay), defaultValue: true);

    public static readonly StyledProperty<bool> ShowPageShadowProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(ShowPageShadow), defaultValue: false);

    public static readonly StyledProperty<bool> BookLookProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(BookLook));

    public static readonly StyledProperty<double> BookProgressProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(BookProgress));

    public bool BookLook
    {
        get => GetValue(BookLookProperty);
        set => SetValue(BookLookProperty, value);
    }

    public double BookProgress
    {
        get => GetValue(BookProgressProperty);
        set => SetValue(BookProgressProperty, value);
    }

    internal const int PhysicalTurnMinimumMs = 420;

    internal static TimeSpan EffectiveTurnDuration(PageTransitionStyle style, int savedMs) =>
        TimeSpan.FromMilliseconds(style is PageTransitionStyle.Curl or PageTransitionStyle.Book ? Math.Max(savedMs, PhysicalTurnMinimumMs) : savedMs);

    public static readonly StyledProperty<ReaderPageFrameStyle> PageFrameStyleProperty =
        AvaloniaProperty.Register<PageCanvas, ReaderPageFrameStyle>(nameof(PageFrameStyle), defaultValue: ReaderPageFrameStyle.None);

    public static readonly StyledProperty<Color> PageFrameColorProperty =
        AvaloniaProperty.Register<PageCanvas, Color>(nameof(PageFrameColor), defaultValue: Colors.Gray);

    public static readonly StyledProperty<ICommand?> ToggleAutoScrollCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ToggleAutoScrollCommand));

    public static readonly StyledProperty<ICommand?> ChapterBoundaryOverscrollCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ChapterBoundaryOverscrollCommand));

    public static readonly StyledProperty<ICommand?> CommandPaletteCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(CommandPaletteCommand));

    public static readonly StyledProperty<ICommand?> ToggleSessionHudCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ToggleSessionHudCommand));

    public static readonly StyledProperty<ICommand?> ToggleWarmShiftCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ToggleWarmShiftCommand));

    public static readonly StyledProperty<ICommand?> CopyPageCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(CopyPageCommand));

    public static readonly StyledProperty<ICommand?> NextProfileCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(NextProfileCommand));

    public static readonly StyledProperty<ICommand?> GoToPageCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(GoToPageCommand));

    public static readonly StyledProperty<bool> SpatialTurnsFlippedProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(SpatialTurnsFlipped));

    public static readonly StyledProperty<bool> ExtraMouseButtonsTurnPagesProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(ExtraMouseButtonsTurnPages));

    public static readonly StyledProperty<TapZoneLayout> PagedTapZoneLayoutProperty =
        AvaloniaProperty.Register<PageCanvas, TapZoneLayout>(nameof(PagedTapZoneLayout), defaultValue: TapZoneLayout.Default);

    public static readonly StyledProperty<TapZoneInvert> PagedTapZoneInvertProperty =
        AvaloniaProperty.Register<PageCanvas, TapZoneInvert>(nameof(PagedTapZoneInvert), defaultValue: TapZoneInvert.None);

    public static readonly StyledProperty<TapZoneLayout> ContinuousTapZoneLayoutProperty =
        AvaloniaProperty.Register<PageCanvas, TapZoneLayout>(nameof(ContinuousTapZoneLayout), defaultValue: TapZoneLayout.Disabled);

    public static readonly StyledProperty<TapZoneInvert> ContinuousTapZoneInvertProperty =
        AvaloniaProperty.Register<PageCanvas, TapZoneInvert>(nameof(ContinuousTapZoneInvert), defaultValue: TapZoneInvert.None);

    public static readonly StyledProperty<bool> TapZonesForMouseProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(TapZonesForMouse), defaultValue: true);

    public static readonly StyledProperty<double> ZoomLevelProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(ZoomLevel), defaultValue: ZoomPanMath.FitZoom,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MinZoomLevelProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(MinZoomLevel), defaultValue: ZoomPanMath.FitZoom);

    public static readonly StyledProperty<double> PanOffsetXProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(PanOffsetX), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> PanOffsetYProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(PanOffsetY), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<ImageFitMode> FitModeProperty =
        AvaloniaProperty.Register<PageCanvas, ImageFitMode>(nameof(FitMode), defaultValue: ImageFitMode.Fit);

    public static readonly StyledProperty<bool> FitOnlyIfOversizedProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(FitOnlyIfOversized));

    public static readonly StyledProperty<double> WheelPanStepProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(WheelPanStep), defaultValue: 1.0);

    public static readonly StyledProperty<int> ManualRotationDegreesProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(ManualRotationDegrees));

    public static readonly StyledProperty<bool> AutoRotateProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(AutoRotate));

    public static readonly StyledProperty<int> PageRotationOverrideDegreesProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(PageRotationOverrideDegrees));

    public static readonly StyledProperty<ReadingMode> ReadingModeProperty =
        AvaloniaProperty.Register<PageCanvas, ReadingMode>(nameof(ReadingMode));

    public static readonly StyledProperty<IPageImageDecoder?> DecoderProperty =
        AvaloniaProperty.Register<PageCanvas, IPageImageDecoder?>(nameof(Decoder));

    public static readonly StyledProperty<int> PageCountProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(PageCount));

    public static readonly StyledProperty<int> CurrentPartProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(CurrentPart));

    public static readonly StyledProperty<int> PartCountProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(PartCount), defaultValue: 1);

    public static readonly StyledProperty<string> PartLabelProperty =
        AvaloniaProperty.Register<PageCanvas, string>(nameof(PartLabel), defaultValue: "");

    public static readonly StyledProperty<double> ScrollOffsetProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(ScrollOffset), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int> CurrentContinuousPageIndexProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(CurrentContinuousPageIndex), defaultValue: -1, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> BrightnessProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(Brightness));

    public static readonly StyledProperty<double> ContrastProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(Contrast));

    public static readonly StyledProperty<double> SaturationProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(Saturation));

    public static readonly StyledProperty<double> GammaProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(Gamma));

    public static readonly StyledProperty<double> WarmthProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(Warmth));

    public static readonly StyledProperty<int> ProcessingVersionProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(ProcessingVersion));

    public static readonly StyledProperty<int> SharpenProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(Sharpen));

    public static readonly StyledProperty<double> PageMarginMultiplierProperty =
        AvaloniaProperty.Register<PageCanvas, double>(nameof(PageMarginMultiplier), defaultValue: 1.0);

    public static readonly StyledProperty<PageTransitionStyle> PageTransitionStyleProperty =
        AvaloniaProperty.Register<PageCanvas, PageTransitionStyle>(nameof(PageTransitionStyle), defaultValue: PageTransitionStyle.None);

    public static readonly StyledProperty<int> PageTransitionDurationMsProperty =
        AvaloniaProperty.Register<PageCanvas, int>(nameof(PageTransitionDurationMs), defaultValue: 250);

    private static readonly Size DefaultEstimatedPageSize = new(660, 1010);

    private bool _isDragging;

    private long _continuousPressTimestamp;

    private Point _dragStartPointer;
    private double _dragStartPanX;
    private double _dragStartPanY;
    private double _dragStartScrollOffset;
    private Point? _touchPressPosition;
    private DateTime _touchPressTime;
    private CompositionCustomVisual? _visual;

    private bool _continuousPushQueued;

    private bool _pagedPushQueued;
    private PageTransitionDirection? _pagedTurnPending;

    private int _pagedChangesSinceFlush;

    private Size[] _estimatedSizesBuffer = Array.Empty<Size>();

    private double _overscrollPull;

    private const double OverscrollThresholdPixels = 220;

    private const double OverscrollMaxBumpPixels = 36;

    private PageTransitionDirection? _pendingTransitionDirection;

    private DateTime? _lastTransitionStartUtc;

    private readonly WheelPageTurnAccumulator _wheelPageTurns = new();

    private Bitmap? _lastRenderedPage;
    private Bitmap? _lastRenderedSecondaryPage;

    private bool _pinchActive;
    private Point _pinchStartOrigin;
    private Point _pinchLastOrigin;
    private double _pinchLastScale = 1.0;
    private DateTime _pinchStartTime;
    private double _pinchStartZoom;

    private ReaderLayoutModel.ContinuousZoomAnchorIdentity _pinchAnchorIdentity;

    private readonly Dictionary<int, Size> _knownPageSizes = new();

    private Bitmap? _detailBitmap;
    private int _detailBitmapForPage = -1;
    private Avalonia.Threading.DispatcherTimer? _detailSettleTimer;
    private const double DetailTierScaleTrigger = 1.15;
    private const double DetailTierZoomTrigger = 1.5;
    private const int DetailTierMaxWidth = 4096;
    private static readonly TimeSpan DetailSettleDelay = TimeSpan.FromMilliseconds(150);

    private static readonly AvaloniaProperty[] RenderAffectingProperties =
    [
        PageProperty, SecondaryPageProperty, HighQualityDisplayProperty, ShowPageShadowProperty, BookLookProperty, BookProgressProperty, PageFrameStyleProperty, PageFrameColorProperty, ZoomLevelProperty, PanOffsetXProperty, PanOffsetYProperty, ProcessingVersionProperty,
        FitModeProperty, FitOnlyIfOversizedProperty, ManualRotationDegreesProperty, AutoRotateProperty, PageRotationOverrideDegreesProperty,
        ReadingModeProperty, DecoderProperty, PageCountProperty, ScrollOffsetProperty, PageMarginMultiplierProperty
    ];

    private static readonly AvaloniaProperty[] AdjustmentProperties =
    [
        BrightnessProperty, ContrastProperty, SaturationProperty, GammaProperty, WarmthProperty, SharpenProperty
    ];

    static PageCanvas()
    {
        FocusableProperty.OverrideDefaultValue<PageCanvas>(true);
        RegisterInputProperties();

        ClipToBoundsProperty.OverrideDefaultValue<PageCanvas>(true);
    }

    public PageCanvas()
    {
        GestureRecognizers.Add(new PinchGestureRecognizer());
        AddHandler(PinchEvent, OnPinch);
        AddHandler(PinchEndedEvent, OnPinchEnded);
        InitializeInput();
    }

    public Bitmap? Page
    {
        get => GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    public Bitmap? SecondaryPage
    {
        get => GetValue(SecondaryPageProperty);
        set => SetValue(SecondaryPageProperty, value);
    }

    public ICommand? LeftCommand
    {
        get => GetValue(LeftCommandProperty);
        set => SetValue(LeftCommandProperty, value);
    }

    public ICommand? RightCommand
    {
        get => GetValue(RightCommandProperty);
        set => SetValue(RightCommandProperty, value);
    }

    public ICommand? FullscreenToggleCommand
    {
        get => GetValue(FullscreenToggleCommandProperty);
        set => SetValue(FullscreenToggleCommandProperty, value);
    }

    public ICommand? ToggleChromeCommand
    {
        get => GetValue(ToggleChromeCommandProperty);
        set => SetValue(ToggleChromeCommandProperty, value);
    }

    public ICommand? SetFitModeCommand
    {
        get => GetValue(SetFitModeCommandProperty);
        set => SetValue(SetFitModeCommandProperty, value);
    }

    public ICommand? RotateClockwiseCommand
    {
        get => GetValue(RotateClockwiseCommandProperty);
        set => SetValue(RotateClockwiseCommandProperty, value);
    }

    public ICommand? PreviousBookmarkCommand
    {
        get => GetValue(PreviousBookmarkCommandProperty);
        set => SetValue(PreviousBookmarkCommandProperty, value);
    }

    public ICommand? NextBookmarkCommand
    {
        get => GetValue(NextBookmarkCommandProperty);
        set => SetValue(NextBookmarkCommandProperty, value);
    }

    public ICommand? JumpBackCommand
    {
        get => GetValue(JumpBackCommandProperty);
        set => SetValue(JumpBackCommandProperty, value);
    }

    public ICommand? ReportBadPageCommand
    {
        get => GetValue(ReportBadPageCommandProperty);
        set => SetValue(ReportBadPageCommandProperty, value);
    }

    public ICommand? RotateCounterClockwiseCommand
    {
        get => GetValue(RotateCounterClockwiseCommandProperty);
        set => SetValue(RotateCounterClockwiseCommandProperty, value);
    }

    public ICommand? ZoomInCommand
    {
        get => GetValue(ZoomInCommandProperty);
        set => SetValue(ZoomInCommandProperty, value);
    }

    public ICommand? ZoomOutCommand
    {
        get => GetValue(ZoomOutCommandProperty);
        set => SetValue(ZoomOutCommandProperty, value);
    }

    public bool ShowPageShadow
    {
        get => GetValue(ShowPageShadowProperty);
        set => SetValue(ShowPageShadowProperty, value);
    }

    public ReaderPageFrameStyle PageFrameStyle
    {
        get => GetValue(PageFrameStyleProperty);
        set => SetValue(PageFrameStyleProperty, value);
    }

    public Color PageFrameColor
    {
        get => GetValue(PageFrameColorProperty);
        set => SetValue(PageFrameColorProperty, value);
    }

    public bool HighQualityDisplay
    {
        get => GetValue(HighQualityDisplayProperty);
        set => SetValue(HighQualityDisplayProperty, value);
    }

    public ICommand? ToggleAutoScrollCommand
    {
        get => GetValue(ToggleAutoScrollCommandProperty);
        set => SetValue(ToggleAutoScrollCommandProperty, value);
    }

    public ICommand? ChapterBoundaryOverscrollCommand
    {
        get => GetValue(ChapterBoundaryOverscrollCommandProperty);
        set => SetValue(ChapterBoundaryOverscrollCommandProperty, value);
    }

    public ICommand? CommandPaletteCommand
    {
        get => GetValue(CommandPaletteCommandProperty);
        set => SetValue(CommandPaletteCommandProperty, value);
    }

    public ICommand? ToggleSessionHudCommand
    {
        get => GetValue(ToggleSessionHudCommandProperty);
        set => SetValue(ToggleSessionHudCommandProperty, value);
    }

    public ICommand? ToggleWarmShiftCommand
    {
        get => GetValue(ToggleWarmShiftCommandProperty);
        set => SetValue(ToggleWarmShiftCommandProperty, value);
    }

    public ICommand? CopyPageCommand
    {
        get => GetValue(CopyPageCommandProperty);
        set => SetValue(CopyPageCommandProperty, value);
    }

    public ICommand? NextProfileCommand
    {
        get => GetValue(NextProfileCommandProperty);
        set => SetValue(NextProfileCommandProperty, value);
    }

    public ICommand? GoToPageCommand
    {
        get => GetValue(GoToPageCommandProperty);
        set => SetValue(GoToPageCommandProperty, value);
    }

    public bool SpatialTurnsFlipped
    {
        get => GetValue(SpatialTurnsFlippedProperty);
        set => SetValue(SpatialTurnsFlippedProperty, value);
    }

    public bool ExtraMouseButtonsTurnPages
    {
        get => GetValue(ExtraMouseButtonsTurnPagesProperty);
        set => SetValue(ExtraMouseButtonsTurnPagesProperty, value);
    }

    public TapZoneLayout PagedTapZoneLayout
    {
        get => GetValue(PagedTapZoneLayoutProperty);
        set => SetValue(PagedTapZoneLayoutProperty, value);
    }

    public TapZoneInvert PagedTapZoneInvert
    {
        get => GetValue(PagedTapZoneInvertProperty);
        set => SetValue(PagedTapZoneInvertProperty, value);
    }

    public TapZoneLayout ContinuousTapZoneLayout
    {
        get => GetValue(ContinuousTapZoneLayoutProperty);
        set => SetValue(ContinuousTapZoneLayoutProperty, value);
    }

    public TapZoneInvert ContinuousTapZoneInvert
    {
        get => GetValue(ContinuousTapZoneInvertProperty);
        set => SetValue(ContinuousTapZoneInvertProperty, value);
    }

    public bool TapZonesForMouse
    {
        get => GetValue(TapZonesForMouseProperty);
        set => SetValue(TapZonesForMouseProperty, value);
    }

    public double ZoomLevel
    {
        get => GetValue(ZoomLevelProperty);
        set => SetValue(ZoomLevelProperty, value);
    }

    public double PanOffsetX
    {
        get => GetValue(PanOffsetXProperty);
        set => SetValue(PanOffsetXProperty, value);
    }

    public double PanOffsetY
    {
        get => GetValue(PanOffsetYProperty);
        set => SetValue(PanOffsetYProperty, value);
    }

    public double WheelPanStep
    {
        get => GetValue(WheelPanStepProperty);
        set => SetValue(WheelPanStepProperty, value);
    }

    public ImageFitMode FitMode
    {
        get => GetValue(FitModeProperty);
        set => SetValue(FitModeProperty, value);
    }

    public bool FitOnlyIfOversized
    {
        get => GetValue(FitOnlyIfOversizedProperty);
        set => SetValue(FitOnlyIfOversizedProperty, value);
    }

    public int ManualRotationDegrees
    {
        get => GetValue(ManualRotationDegreesProperty);
        set => SetValue(ManualRotationDegreesProperty, value);
    }

    public int PageRotationOverrideDegrees
    {
        get => GetValue(PageRotationOverrideDegreesProperty);
        set => SetValue(PageRotationOverrideDegreesProperty, value);
    }

    public bool AutoRotate
    {
        get => GetValue(AutoRotateProperty);
        set => SetValue(AutoRotateProperty, value);
    }

    public ReadingMode ReadingMode
    {
        get => GetValue(ReadingModeProperty);
        set => SetValue(ReadingModeProperty, value);
    }

    public IPageImageDecoder? Decoder
    {
        get => GetValue(DecoderProperty);
        set => SetValue(DecoderProperty, value);
    }

    public int PageCount
    {
        get => GetValue(PageCountProperty);
        set => SetValue(PageCountProperty, value);
    }

    public int CurrentPart
    {
        get => GetValue(CurrentPartProperty);
        private set => SetValue(CurrentPartProperty, value);
    }

    public int PartCount
    {
        get => GetValue(PartCountProperty);
        private set => SetValue(PartCountProperty, value);
    }

    public string PartLabel
    {
        get => GetValue(PartLabelProperty);
        private set => SetValue(PartLabelProperty, value);
    }

    public double ScrollOffset
    {
        get => GetValue(ScrollOffsetProperty);
        set => SetValue(ScrollOffsetProperty, value);
    }

    public int CurrentContinuousPageIndex
    {
        get => GetValue(CurrentContinuousPageIndexProperty);
        set => SetValue(CurrentContinuousPageIndexProperty, value);
    }

    public double MinZoomLevel
    {
        get => GetValue(MinZoomLevelProperty);
        set => SetValue(MinZoomLevelProperty, value);
    }

    public double Brightness
    {
        get => GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    public double Contrast
    {
        get => GetValue(ContrastProperty);
        set => SetValue(ContrastProperty, value);
    }

    public double Saturation
    {
        get => GetValue(SaturationProperty);
        set => SetValue(SaturationProperty, value);
    }

    public double Gamma
    {
        get => GetValue(GammaProperty);
        set => SetValue(GammaProperty, value);
    }

    public double Warmth
    {
        get => GetValue(WarmthProperty);
        set => SetValue(WarmthProperty, value);
    }

    public int ProcessingVersion
    {
        get => GetValue(ProcessingVersionProperty);
        set => SetValue(ProcessingVersionProperty, value);
    }

    public int Sharpen
    {
        get => GetValue(SharpenProperty);
        set => SetValue(SharpenProperty, value);
    }

    public double PageMarginMultiplier
    {
        get => GetValue(PageMarginMultiplierProperty);
        set => SetValue(PageMarginMultiplierProperty, value);
    }

    public PageTransitionStyle PageTransitionStyle
    {
        get => GetValue(PageTransitionStyleProperty);
        set => SetValue(PageTransitionStyleProperty, value);
    }

    public int PageTransitionDurationMs
    {
        get => GetValue(PageTransitionDurationMsProperty);
        set => SetValue(PageTransitionDurationMsProperty, value);
    }

    private bool IsContinuous => ReadingMode is ReadingMode.VerticalContinuous or ReadingMode.HorizontalContinuous or ReadingMode.HorizontalContinuousRightToLeft or ReadingMode.Webtoon;

    private bool IsPagedVertical => ReadingMode == ReadingMode.TopToBottom;

    private (ICommand? Command, PageTransitionDirection Direction) ForwardTurn =>
        IsPagedVertical ? (RightCommand, PageTransitionDirection.Down) : (RightCommand, PageTransitionDirection.Right);

    private (ICommand? Command, PageTransitionDirection Direction) BackwardTurn =>
        IsPagedVertical ? (LeftCommand, PageTransitionDirection.Up) : (LeftCommand, PageTransitionDirection.Left);

    private bool ExecuteReadingOrderTurn(bool forward) => ExecuteTurn(SpatialTurnsFlipped ? !forward : forward);

    private bool ExecuteTurn(bool forward)
    {
        if (!IsContinuous && TryStepPart(forward))
        {
            return true;
        }

        NoteTurnDirection(forward);
        var (command, direction) = forward ? ForwardTurn : BackwardTurn;
        bool executed = ExecuteDirectional(command, direction);
        if (executed && !IsContinuous)
        {
            LandOnPartAfterPageTurn(forward);
        }

        return executed;
    }

    private PixelSize EffectivePartContentSize() =>
        SecondaryPage is { } secondary && Page is { } primary
            ? SpreadLayoutMath.ComputeCombinedSize(primary.PixelSize, secondary.PixelSize).Combined
            : EffectivePixelSize();

    private (int Cols, int Rows) ComputeCurrentPartGrid() =>
        PagePartMath.ComputePartGrid(Bounds.Size, EffectivePartContentSize(), ZoomLevel, FitMode, FitOnlyIfOversized);

    private void UpdatePartLabel()
    {
        if (IsContinuous || Page is null)
        {
            PartCount = 1;
            CurrentPart = 0;
            PartLabel = "";
            return;
        }

        if (GuidedPartLabel(out int panelCount, out int panelCurrent) is { } panelLabel)
        {
            PartCount = panelCount;
            CurrentPart = panelCurrent;
            PartLabel = panelLabel;
            return;
        }

        var grid = ComputeCurrentPartGrid();
        int count = PagePartMath.PartCount(grid);
        PartCount = count;
        CurrentPart = count <= 1
            ? 0
            : PagePartMath.FindNearestPart(grid, Bounds.Size, EffectivePartContentSize(),
                ZoomPanMath.ComputeBaseScale(Bounds.Size, EffectivePartContentSize(), FitMode, FitOnlyIfOversized) * ZoomLevel,
                PanOffsetX, PanOffsetY, ReadingMode == ReadingMode.RightToLeft);
        PartLabel = count > 1 ? $"Part {CurrentPart + 1}/{count}" : "";
    }

    private bool TryStepPart(bool forward)
    {
        if (Page is null)
        {
            return false;
        }

        if (GuidedActive)
        {
            return TryStepPanel(forward);
        }

        var grid = ComputeCurrentPartGrid();
        int count = PagePartMath.PartCount(grid);
        if (count <= 1)
        {
            return false;
        }

        var content = EffectivePartContentSize();
        double scale = ZoomPanMath.ComputeBaseScale(Bounds.Size, content, FitMode, FitOnlyIfOversized) * ZoomLevel;
        bool rtl = ReadingMode == ReadingMode.RightToLeft;
        int current = PagePartMath.FindNearestPart(grid, Bounds.Size, content, scale, PanOffsetX, PanOffsetY, rtl);
        int next = forward ? current + 1 : current - 1;
        if (next < 0 || next >= count)
        {
            return false;
        }

        var (x, y) = PagePartMath.PanForPart(next, grid, Bounds.Size, content, scale, ZoomLevel, rtl, FitMode, FitOnlyIfOversized);
        PanOffsetX = x;
        PanOffsetY = y;
        return true;
    }

    private void LandOnPartAfterPageTurn(bool forward)
    {
        if (Page is null || GuidedActive)
        {
            return;
        }

        var grid = ComputeCurrentPartGrid();
        int count = PagePartMath.PartCount(grid);
        var content = EffectivePartContentSize();
        double scale = ZoomPanMath.ComputeBaseScale(Bounds.Size, content, FitMode, FitOnlyIfOversized) * ZoomLevel;
        bool rtl = ReadingMode == ReadingMode.RightToLeft;
        int landingPart = forward ? 0 : count - 1;

        var (x, y) = PagePartMath.PanForPart(landingPart, grid, Bounds.Size, content, scale, ZoomLevel, rtl, FitMode, FitOnlyIfOversized);
        PanOffsetX = x;
        PanOffsetY = y;
    }

    private ReaderLayoutModel.Axis ContinuousAxis => ReadingMode is ReadingMode.HorizontalContinuous or ReadingMode.HorizontalContinuousRightToLeft ? ReaderLayoutModel.Axis.Horizontal : ReaderLayoutModel.Axis.Vertical;

    private bool IsContinuousReversed => ReadingMode == ReadingMode.HorizontalContinuousRightToLeft;

    private double ContinuousMainAxisGap => ReadingMode == ReadingMode.Webtoon ? 0.0 : ContinuousModeGapPixels;

    private const double ContinuousModeGapPixels = 16;

    private const double ContinuousMaxZoom = ZoomPanMath.MaxZoom;

    private const double ContinuousDoubleTapZoom = 2.5;

    private int EffectiveRotationDegrees() =>
        (ZoomPanMath.ComposeRotationDegrees(ManualRotationDegrees, AutoRotate, Page?.PixelSize ?? default) + PageRotationOverrideDegrees) % 360;

    private PixelSize EffectivePixelSize()
    {
        var pixelSize = Page?.PixelSize ?? default;
        return EffectiveRotationDegrees() is 90 or 270 ? new PixelSize(pixelSize.Height, pixelSize.Width) : pixelSize;
    }

    public Rect GetCurrentImageBounds()
    {
        var effectivePixelSize = EffectivePixelSize();
        double scale = ZoomPanMath.ComputeBaseScale(Bounds.Size, effectivePixelSize, FitMode, FitOnlyIfOversized) * ZoomLevel;
        var (panX, panY) = ZoomPanMath.ClampPan(Bounds.Size, effectivePixelSize, ZoomLevel, PanOffsetX, PanOffsetY, FitMode, FitOnlyIfOversized);

        double centerX = Bounds.X + (Bounds.Width / 2) + panX;
        double centerY = Bounds.Y + (Bounds.Height / 2) + panY;
        double width = effectivePixelSize.Width * scale;
        double height = effectivePixelSize.Height * scale;

        return new Rect(centerX - (width / 2), centerY - (height / 2), width, height);
    }

    private bool CanPan() => ZoomLevel > ZoomPanMath.FitZoom || ZoomPanMath.HasOverflow(Bounds.Size, EffectivePixelSize(), ZoomLevel, FitMode, FitOnlyIfOversized);

    private Size[] EstimatedPageSizes()
    {
        if (_estimatedSizesBuffer.Length != PageCount)
        {
            _estimatedSizesBuffer = new Size[PageCount];
        }

        for (int i = 0; i < PageCount; i++)
        {
            _estimatedSizesBuffer[i] = _knownPageSizes.TryGetValue(i, out var known) ? known : DefaultEstimatedPageSize;
        }

        return _estimatedSizesBuffer;
    }

    public void ScrollToPage(int pageIndex)
    {
        if (!IsContinuous || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        double target = ReaderLayoutModel.ComputeStackOffsetOfPage(EstimatedPageSizes(), pageIndex, Bounds.Size, ContinuousAxis, ZoomLevel, ContinuousMainAxisGap);

        if (System.Diagnostics.Stopwatch.GetElapsedTime(_documentShownTimestamp).TotalSeconds > 0.5)
        {
            GlideOrJumpTo(target);
        }
        else
        {
            ScrollOffset = ClampScrollOffset(target);
        }
    }

    private long _documentShownTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();

    private void HandleContinuousWheelScroll(double wheelDeltaY)
    {
        double from = ScrollGoal ?? ScrollOffset;
        double proposed = from - (wheelDeltaY * WheelPanStep * WheelScrollStepPixels);
        double clamped = ClampScrollOffset(proposed);

        if (clamped != from)
        {
            if (TryGlideWheel(proposed))
            {
                if (_overscrollPull != 0)
                {
                    _overscrollPull = 0;
                    PushContinuousVisualData();
                }

                return;
            }

            ScrollOffset = clamped;
            if (_overscrollPull != 0)
            {
                _overscrollPull = 0;
                PushContinuousVisualData();
            }

            return;
        }

        double overshoot = proposed - clamped;
        _overscrollPull += overshoot;

        if (Math.Abs(_overscrollPull) >= OverscrollThresholdPixels)
        {
            bool forward = _overscrollPull > 0;
            _overscrollPull = 0;
            PushContinuousVisualData();
            TryExecuteWithParameter(ChapterBoundaryOverscrollCommand, forward);
            return;
        }

        PushContinuousVisualData();
    }

    private double ClampScrollOffset(double proposed)
    {
        if (PageCount <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return 0;
        }

        double viewportMainSize = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Height : Bounds.Width;
        double total = ReaderLayoutModel.ComputeTotalMainAxisSize(EstimatedPageSizes(), Bounds.Size, ContinuousAxis, ZoomLevel, ContinuousMainAxisGap);
        double maxScroll = Math.Max(0, total - viewportMainSize);
        return Math.Clamp(proposed, 0, maxScroll);
    }

    private double ClampContinuousCrossAxisPan(double proposed)
    {
        double viewportCrossSize = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Width : Bounds.Height;
        double crossAxisSize = viewportCrossSize * ZoomLevel;
        double maxPan = Math.Max(0, (crossAxisSize - viewportCrossSize) / 2);
        return Math.Clamp(proposed, -maxPan, maxPan);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        var elementVisual = ElementComposition.GetElementVisual(this);
        if (elementVisual is null)
        {
            return;
        }

        _visual = elementVisual.Compositor.CreateCustomVisual(new ReaderPageVisualHandler());
        ElementComposition.SetElementChildVisual(this, _visual);
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        _visual.ClipToBounds = true;

        if (Decoder is Paperbunkr.App.Services.Reader.IReaderPageSource decodeService)
        {
            decodeService.BackgroundDecodeCompleted -= OnBackgroundDecodeCompleted;
            decodeService.BackgroundDecodeCompleted += OnBackgroundDecodeCompleted;
            decodeService.PageSizeAvailable -= OnPageSizeAvailable;
            decodeService.PageSizeAvailable += OnPageSizeAvailable;
        }

        PushRenderData();
        PushAdjustmentData();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ElementComposition.SetElementChildVisual(this, null);
        _visual = null;

        if (Decoder is Paperbunkr.App.Services.Reader.IReaderPageSource decodeService)
        {
            decodeService.BackgroundDecodeCompleted -= OnBackgroundDecodeCompleted;
            decodeService.PageSizeAvailable -= OnPageSizeAvailable;
        }

        _detailSettleTimer?.Stop();
        ClearDetail();
    }

    private void OnBackgroundDecodeCompleted(int pageIndex)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (IsContinuous)
            {
                RequestContinuousPush();
            }
        });
    }

    private void OnPageSizeAvailable(int pageIndex, PixelSize size)
    {
        Dispatcher.UIThread.Post(() =>
        {
            SetKnownPageSize(pageIndex, new Size(size.Width, size.Height));
            if (IsContinuous)
            {
                RequestContinuousPush();
            }
        });
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        OnPanelPropertyChanged(change);
        if (change.Property == PageProperty || change.Property == SecondaryPageProperty
            || change.Property == BoundsProperty || change.Property == ZoomLevelProperty
            || change.Property == PanOffsetXProperty || change.Property == PanOffsetYProperty
            || change.Property == FitModeProperty || change.Property == FitOnlyIfOversizedProperty
            || change.Property == ReadingModeProperty || change.Property == ManualRotationDegreesProperty
            || change.Property == AutoRotateProperty || change.Property == PageRotationOverrideDegreesProperty
            || change.Property == PanelsProperty || change.Property == GuidedViewProperty)
        {
            UpdatePartLabel();
        }

        if (change.Property == DecoderProperty)
        {
            if (change.OldValue is Paperbunkr.App.Services.Reader.IReaderPageSource oldDecodeService)
            {
                oldDecodeService.BackgroundDecodeCompleted -= OnBackgroundDecodeCompleted;
                oldDecodeService.PageSizeAvailable -= OnPageSizeAvailable;
            }

            if (change.NewValue is Paperbunkr.App.Services.Reader.IReaderPageSource newDecodeService)
            {
                newDecodeService.BackgroundDecodeCompleted += OnBackgroundDecodeCompleted;
                newDecodeService.PageSizeAvailable += OnPageSizeAvailable;
            }

            _knownPageSizes.Clear();
            _detailSettleTimer?.Stop();
            ClearDetail();

            _pendingTransitionDirection = null;

            _lastRenderedPage = null;
            _lastRenderedSecondaryPage = null;

            _overscrollPull = 0;

            _wheelPageTurns.Reset();
        }

        if (change.Property == PageProperty && !IsContinuous)
        {
            _detailSettleTimer?.Stop();
            ClearDetail();

            if (_pendingTransitionDirection is { } dir)
            {
                _pagedTurnPending = dir;
            }
            _pendingTransitionDirection = null;
            _pagedChangesSinceFlush++;

            RequestPagedPush();
            return;
        }

        if (change.Property == ZoomLevelProperty && IsContinuous)
        {
            ScrollOffset = ClampScrollOffset(ScrollOffset);
            PanOffsetX = ClampContinuousCrossAxisPan(PanOffsetX);
            PanOffsetY = ClampContinuousCrossAxisPan(PanOffsetY);
        }

        if (change.Property == ScrollOffsetProperty)
        {
            CancelScrollGlideUnlessOwn();
        }

        if (change.Property == PageCountProperty)
        {
            _documentShownTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            _scrollGoal = null;
            _scrollTween = null;
        }

        if (change.Property == ScrollOffsetProperty && IsContinuous)
        {
            double clamped = ClampScrollOffset(ScrollOffset);
            if (clamped != ScrollOffset)
            {
                ScrollOffset = clamped;
                return;
            }
        }

        if (change.Property == BoundsProperty && _visual is not null)
        {
            _visual.Size = new Vector(Bounds.Width, Bounds.Height);
            PushRenderData();
            return;
        }

        if (Array.IndexOf(RenderAffectingProperties, change.Property) >= 0)
        {
            bool isContinuousScrollOrPan = IsContinuous && (change.Property == ScrollOffsetProperty
                || change.Property == PanOffsetXProperty
                || change.Property == PanOffsetYProperty);

            if (isContinuousScrollOrPan)
            {
                RequestContinuousPush();
            }
            else if (!IsContinuous)
            {
                RequestPagedPush();
            }
            else
            {
                PushRenderData();
            }
        }

        if (Array.IndexOf(AdjustmentProperties, change.Property) >= 0)
        {
            PushAdjustmentData();
        }
    }

    private void PushRenderData()
    {
        if (IsContinuous)
        {
            PushContinuousVisualData();
        }
        else
        {
            PushPagedVisualData();
        }
    }

    private void RequestContinuousPush()
    {
        if (_continuousPushQueued)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            PushContinuousVisualData();
            return;
        }

        _continuousPushQueued = true;
        topLevel.RequestAnimationFrame(_ =>
        {
            _continuousPushQueued = false;
            if (IsContinuous)
            {
                PushContinuousVisualData();
            }
        });
    }

    private void RequestPagedPush()
    {
        if (_pagedPushQueued)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            FlushPagedPush();
            return;
        }

        _pagedPushQueued = true;
        topLevel.RequestAnimationFrame(_ =>
        {
            _pagedPushQueued = false;
            FlushPagedPush();
        });
    }

    private void FlushPagedPush()
    {
        if (IsContinuous)
        {
            _pagedTurnPending = null;
            _pagedChangesSinceFlush = 0;
            return;
        }

        var turn = _pagedTurnPending;
        _pagedTurnPending = null;

        bool burst = _pagedChangesSinceFlush > 1;
        _pagedChangesSinceFlush = 0;

        bool throttleCleared = _lastTransitionStartUtc is null
            || (DateTime.UtcNow - _lastTransitionStartUtc.Value).TotalMilliseconds >= PageTransitionDurationMs;

        if (turn is { } direction
            && !burst
            && PageTransitionStyle != PageTransitionStyle.None
            && MotionPolicy.AllowsMotion(MotionRole.Travel)
            && throttleCleared
            && _lastRenderedPage is { } oldBitmap
            && !ReferenceEquals(oldBitmap, Page)
            && Page is not null)
        {
            bool isRightToLeft = ReadingMode == ReadingMode.RightToLeft;
            var transition = new ReaderPageTransitionData(
                new Rect(Bounds.Size), oldBitmap, Page, HighQualityDisplay, ZoomLevel * PageMarginMultiplier, PanOffsetX, PanOffsetY,
                FitMode, FitOnlyIfOversized, EffectiveRotationDegrees(), PageTransitionStyle, EffectiveTurnDuration(PageTransitionStyle, PageTransitionDurationMs), direction,
                _lastRenderedSecondaryPage, SecondaryPage, isRightToLeft, OldIsRightToLeft: isRightToLeft, BookLook: BookLook, BookProgress: BookProgress);

            _lastTransitionStartUtc = DateTime.UtcNow;
            _lastRenderedPage = Page;
            _lastRenderedSecondaryPage = SecondaryPage;
            _visual?.SendHandlerMessage(transition);

            (Decoder as Services.Reader.IReaderPageSource)?.SuppressFringePrefetch(PageTransitionDurationMs + 40);
            return;
        }

        PushPagedVisualData();
    }

    private void PushAdjustmentData() =>
        _visual?.SendHandlerMessage(new AdjustmentVisualData(Brightness, Contrast, Saturation, Gamma, Warmth, Sharpen));

    public void PlayReflowTransition(Bitmap? oldPrimary, Bitmap? oldSecondary, bool oldIsRightToLeft)
    {
        if (PageTransitionStyle == PageTransitionStyle.None || !MotionPolicy.AllowsMotion(MotionRole.Travel) || oldPrimary is null || Page is null)
        {
            return;
        }

        bool throttleCleared = _lastTransitionStartUtc is null
            || (DateTime.UtcNow - _lastTransitionStartUtc.Value).TotalMilliseconds >= PageTransitionDurationMs;
        if (!throttleCleared)
        {
            return;
        }

        bool isRightToLeft = ReadingMode == ReadingMode.RightToLeft;
        var transition = new ReaderPageTransitionData(
            new Rect(Bounds.Size), oldPrimary, Page, HighQualityDisplay, ZoomLevel * PageMarginMultiplier, PanOffsetX, PanOffsetY,
            FitMode, FitOnlyIfOversized, EffectiveRotationDegrees(), PageTransitionStyle.Crossfade, TimeSpan.FromMilliseconds(PageTransitionDurationMs),
            PageTransitionDirection.Right, oldSecondary, SecondaryPage, isRightToLeft, oldIsRightToLeft);

        _lastTransitionStartUtc = DateTime.UtcNow;
        _lastRenderedPage = Page;
        _lastRenderedSecondaryPage = SecondaryPage;
        _visual?.SendHandlerMessage(transition);
    }

    private void PushPagedVisualData()
    {
        Bitmap? primary = ResolvePagedPrimaryBitmap();

        _visual?.SendHandlerMessage(new ReaderPageVisualData(
            new Rect(Bounds.Size), primary, HighQualityDisplay, ZoomLevel * PageMarginMultiplier, PanOffsetX, PanOffsetY,
            FitMode, FitOnlyIfOversized, EffectiveRotationDegrees(), SecondaryPage, ReadingMode == ReadingMode.RightToLeft,
            ShowShadow: ShowPageShadow, FrameStyle: PageFrameStyle, FrameColor: PageFrameColor, BookLook: BookLook, BookProgress: BookProgress));

        _lastRenderedPage = Page;
        _lastRenderedSecondaryPage = SecondaryPage;
    }

    private Bitmap? ResolvePagedPrimaryBitmap()
    {
        if (Page is null || SecondaryPage is not null || Decoder is not Services.Reader.IReaderPageSource src)
        {
            ClearDetail();
            return Page;
        }

        double onScreenWidth = PagedOnScreenWidth();
        bool wantsDetail = ZoomLevel >= DetailTierZoomTrigger
                           && onScreenWidth > Page.PixelSize.Width * DetailTierScaleTrigger;

        if (!wantsDetail)
        {
            ClearDetail();
            _detailSettleTimer?.Stop();
            return Page;
        }

        if (_detailBitmap is { } detail && _detailBitmapForPage == src.ActivePageIndex
            && detail.PixelSize.Width >= onScreenWidth * 0.9)
        {
            return detail;
        }

        ArmDetailTimer();
        return Page;
    }

    private double PagedOnScreenWidth()
    {
        if (Page is null)
        {
            return 0;
        }
        double scale = ZoomPanMath.ComputeBaseScale(Bounds.Size, Page.PixelSize, FitMode, FitOnlyIfOversized) * ZoomLevel * PageMarginMultiplier;
        return Page.PixelSize.Width * scale;
    }

    private void ArmDetailTimer()
    {
        _detailSettleTimer ??= new Avalonia.Threading.DispatcherTimer { Interval = DetailSettleDelay };
        if (_detailSettleTimerHandlerHooked is false)
        {
            _detailSettleTimer.Tick += OnDetailSettleTick;
            _detailSettleTimerHandlerHooked = true;
        }
        _detailSettleTimer.Stop();
        _detailSettleTimer.Start();
    }

    private bool _detailSettleTimerHandlerHooked;

    private void OnDetailSettleTick(object? sender, EventArgs e)
    {
        _detailSettleTimer?.Stop();

        if (Page is null || SecondaryPage is not null || Decoder is not Services.Reader.IReaderPageSource src || src.ActivePageIndex < 0)
        {
            return;
        }

        double onScreenWidth = PagedOnScreenWidth();
        if (ZoomLevel < DetailTierZoomTrigger || onScreenWidth <= Page.PixelSize.Width * DetailTierScaleTrigger)
        {
            return;
        }

        int targetWidth = Math.Min(DetailTierMaxWidth, Math.Max(1, (int)Math.Ceiling(onScreenWidth)));
        int targetHeight = Math.Max(1, (int)Math.Round(targetWidth * (double)Page.PixelSize.Height / Page.PixelSize.Width));

        try
        {
            var fresh = src.GetDetailPage(src.ActivePageIndex, new PixelSize(targetWidth, targetHeight));
            _detailBitmap = fresh;
            _detailBitmapForPage = src.ActivePageIndex;
            PushRenderData();
        }
        catch
        {
        }
    }

    private void ClearDetail()
    {
        _detailBitmap = null;
        _detailBitmapForPage = -1;

        if (Decoder is Services.Reader.IReaderPageSource src)
        {
            src.ReleaseDetail();
        }
    }

    private void PushContinuousVisualData()
    {
        if (_visual is null || Decoder is null || PageCount <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            _visual?.SendHandlerMessage(new ReaderContinuousVisualData(Bounds.Size, Array.Empty<ContinuousPageEntry>(), HighQualityDisplay, PageFrameStyle, PageFrameColor));
            return;
        }

        var estimatedSizes = EstimatedPageSizes();

        double crossAxisPan = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? PanOffsetX : PanOffsetY;

        double bumpMagnitude = ReaderLayoutModel.ComputeOverscrollBump(Math.Abs(_overscrollPull), OverscrollMaxBumpPixels);
        double effectiveScrollOffset = ScrollOffset + (Math.Sign(_overscrollPull) * bumpMagnitude);

        var layout = ReaderLayoutModel.ComputeContinuousLayout(estimatedSizes, effectiveScrollOffset, Bounds.Size, ContinuousAxis,
            zoom: ZoomLevel * PageMarginMultiplier, crossAxisPanOffset: crossAxisPan, mainAxisGap: ContinuousMainAxisGap, reverseMainAxis: IsContinuousReversed);

        if (layout.Count == 0)
        {
            _visual.SendHandlerMessage(new ReaderContinuousVisualData(Bounds.Size, Array.Empty<ContinuousPageEntry>(), HighQualityDisplay, PageFrameStyle, PageFrameColor));
            return;
        }

        int nearest = ReaderLayoutModel.NearestPageToViewportCenter(layout, Bounds.Size, ContinuousAxis);
        if (nearest >= 0)
        {
            CurrentContinuousPageIndex = nearest;
        }

        var decodeService = Decoder as Paperbunkr.App.Services.Reader.IReaderPageSource;
        if (decodeService is not null)
        {
            int viewportCrossSize = (int)(ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Width : Bounds.Height);
            decodeService.SetViewportWidth(Math.Max(1, viewportCrossSize));
            decodeService.SetVirtualizationWindow(layout[0].Index, layout[^1].Index, BuildScrollWindowHint(layout));

            for (int i = layout[0].Index; i <= layout[^1].Index; i++)
            {
                if (!_knownPageSizes.ContainsKey(i))
                {
                    decodeService.RequestPageSize(i);
                }
            }
        }

        bool primeCentrePage = decodeService is not null && decodeService.DecodedPageCount == 0;

        var entries = new List<ContinuousPageEntry>(layout.Count);
        foreach (var page in layout)
        {
            if (decodeService is not null && decodeService.IsKnownBandableStrip(page.Index) && _knownPageSizes.TryGetValue(page.Index, out var nativeSize))
            {
                entries.Add(BuildStripBandEntry(decodeService, page, nativeSize));
                continue;
            }

            Bitmap? bitmap;
            try
            {
                bool blockDecode = decodeService is null || (primeCentrePage && page.Index == nearest);
                bitmap = blockDecode ? Decoder.GetPage(page.Index) : decodeService!.TryGetCachedPage(page.Index);
                if (bitmap is not null)
                {
                    SetKnownPageSize(page.Index, new Size(bitmap.PixelSize.Width, bitmap.PixelSize.Height));
                }
            }
            catch
            {
                bitmap = null;
            }

            entries.Add(new ContinuousPageEntry(page.Rect, bitmap));
        }

        RecordBlankVisiblePages(entries);
        _visual.SendHandlerMessage(new ReaderContinuousVisualData(Bounds.Size, entries, HighQualityDisplay, PageFrameStyle, PageFrameColor));
    }

    private const long ScrollDirectionHoldMs = 250;

    private double _lastPushedScrollOffset;
    private int _scrollDirection;
    private long _scrollDirectionUntilTick;

    private void SetKnownPageSize(int pageIndex, Size size)
    {
        double delta = 0;
        if (_knownPageSizes.TryGetValue(pageIndex, out var old) && HasSameAspect(old, size))
        {
            _knownPageSizes[pageIndex] = size;
            return;
        }

        if (IsContinuous && PageCount > 0 && pageIndex >= 0 && pageIndex < PageCount && Bounds.Width > 0 && Bounds.Height > 0)
        {
            double[] mainSizes = ComputeMainAxisSizes(EstimatedPageSizes());
            delta = ScrollAnchor.OffsetDelta(mainSizes, ContinuousMainAxisGap, ScrollOffset, pageIndex, MainAxisSizeOf(size));
        }

        _knownPageSizes[pageIndex] = size;

        if (delta != 0)
        {
            Paperbunkr.App.Services.Reader.ReaderPerfStats.Current.RecordLayoutShift(delta);
            _lastPushedScrollOffset += delta;
            ScrollOffset += delta;
        }
    }

    private static bool HasSameAspect(Size a, Size b)
    {
        if (a.Width <= 0 || b.Width <= 0 || a.Height <= 0 || b.Height <= 0)
        {
            return false;
        }

        return Math.Abs((a.Height / a.Width) - (b.Height / b.Width)) < 0.001;
    }

    private double MainAxisSizeOf(Size native)
    {
        bool vertical = ContinuousAxis == ReaderLayoutModel.Axis.Vertical;
        double viewportCross = vertical ? Bounds.Width : Bounds.Height;
        double crossAxisSize = viewportCross * ZoomLevel * PageMarginMultiplier;
        double nativeCross = vertical ? native.Width : native.Height;
        double nativeMain = vertical ? native.Height : native.Width;
        return nativeCross > 0 ? nativeMain * (crossAxisSize / nativeCross) : 0;
    }

    private double[] ComputeMainAxisSizes(Size[] sizes)
    {
        var result = new double[sizes.Length];
        for (int i = 0; i < sizes.Length; i++)
        {
            result[i] = MainAxisSizeOf(sizes[i]);
        }

        return result;
    }

    private Paperbunkr.App.Services.Reader.ScrollWindowHint BuildScrollWindowHint(IReadOnlyList<ReaderLayoutModel.LayoutPage> layout)
    {
        bool vertical = ContinuousAxis == ReaderLayoutModel.Axis.Vertical;
        double viewMain = vertical ? Bounds.Height : Bounds.Width;
        int visibleMin = int.MaxValue;
        int visibleMax = int.MinValue;
        foreach (var page in layout)
        {
            double start = vertical ? page.Rect.Top : page.Rect.Left;
            double end = vertical ? page.Rect.Bottom : page.Rect.Right;
            if (end > 0 && start < viewMain)
            {
                visibleMin = Math.Min(visibleMin, page.Index);
                visibleMax = Math.Max(visibleMax, page.Index);
            }
        }

        if (visibleMin > visibleMax)
        {
            visibleMin = layout[0].Index;
            visibleMax = layout[^1].Index;
        }

        long now = Environment.TickCount64;
        double moved = ScrollOffset - _lastPushedScrollOffset;
        if (Math.Abs(moved) > 0.5)
        {
            _scrollDirection = Math.Sign(moved);
            _scrollDirectionUntilTick = now + ScrollDirectionHoldMs;
        }
        else if (now > _scrollDirectionUntilTick)
        {
            _scrollDirection = 0;
        }

        _lastPushedScrollOffset = ScrollOffset;
        return new Paperbunkr.App.Services.Reader.ScrollWindowHint(visibleMin, visibleMax, _scrollDirection, SustainedScroll: _scrollDirection != 0);
    }

    private void RecordBlankVisiblePages(List<ContinuousPageEntry> entries)
    {
        double viewMain = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Height : Bounds.Width;
        int blank = 0;
        foreach (var entry in entries)
        {
            if (entry.Bitmap is not null || entry.Bands is not null)
            {
                continue;
            }

            double start = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? entry.Rect.Top : entry.Rect.Left;
            double end = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? entry.Rect.Bottom : entry.Rect.Right;
            if (end > 0 && start < viewMain)
            {
                blank++;
            }
        }

        Paperbunkr.App.Services.Reader.ReaderPerfStats.Current.RecordBlankPages(blank);
    }

    private ContinuousPageEntry BuildStripBandEntry(Paperbunkr.App.Services.Reader.IReaderPageSource decodeService, ReaderLayoutModel.LayoutPage page, Size nativeSize)
    {
        int bandHeight = decodeService.BandHeight;
        double nativeMain = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? nativeSize.Height : nativeSize.Width;
        double displayMain = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Height : page.Rect.Width;
        int bandCount = Math.Max(1, (int)Math.Ceiling(nativeMain / bandHeight));

        var viewport = new Rect(Bounds.Size);
        double stripStart = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Top : page.Rect.Left;
        double viewportStart = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? viewport.Top : viewport.Left;
        double viewportEnd = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? viewport.Bottom : viewport.Right;

        var view = Paperbunkr.App.Services.Reader.StripBandPlan.BandsInView(stripStart, displayMain, nativeMain, viewportStart, viewportEnd, bandHeight);
        if (view.Reach == Paperbunkr.App.Services.Reader.StripReach.Far)
        {
            return new ContinuousPageEntry(page.Rect, null, Array.Empty<StripBandSlot>());
        }

        int minBand = view.MinBand;
        int maxBand = view.MaxBand;
        decodeService.SetStripBandWindow(page.Index, minBand, maxBand, edgeOnly: view.Reach == Paperbunkr.App.Services.Reader.StripReach.Near);

        int slotMin = Math.Max(0, minBand - 1);
        int slotMax = Math.Min(bandCount - 1, maxBand + 1);
        var bands = new List<StripBandSlot>(slotMax - slotMin + 1);
        for (int b = slotMin; b <= slotMax; b++)
        {
            var bitmap = decodeService.TryGetCachedBand(page.Index, b);
            var rect = ReaderLayoutModel.ComputeStripBandRect(page.Rect, nativeSize, ContinuousAxis, b, bandHeight);
            bands.Add(new StripBandSlot(rect, bitmap));
        }

        return new ContinuousPageEntry(page.Rect, null, bands);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();

        var role = PointerButtonPolicy.Classify(e.GetCurrentPoint(this).Properties.PointerUpdateKind);
        if (!PointerButtonPolicy.MayAct(role))
        {
            return;
        }

        if (IsContinuous)
        {
            _isDragging = true;
            _continuousPressTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            _dragStartPointer = e.GetPosition(this);
            _dragStartScrollOffset = ScrollOffset;
            _dragStartPanX = PanOffsetX;
            _dragStartPanY = PanOffsetY;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (e.ClickCount == 2)
        {
            UndoTapTurnForDoubleClick(e.GetPosition(this));

            if (!TrySmartDoubleClick(e.GetPosition(this)))
            {
                _smartRestore = null;
                ToggleZoom(e.GetPosition(this));
            }

            e.Handled = true;
            return;
        }

        bool isTouch = e.Pointer.Type == PointerType.Touch;
        if (isTouch)
        {
            _touchPressPosition = e.GetPosition(this);
            _touchPressTime = DateTime.UtcNow;
        }

        if (CanPan())
        {
            _isDragging = true;
            _dragStartPointer = e.GetPosition(this);
            _dragStartPanX = PanOffsetX;
            _dragStartPanY = PanOffsetY;
            _panPressTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            _panPressWasGuided = GuidedSteps;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        InvokeTapZone(e.GetPosition(this), e.Pointer.Type);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isDragging)
        {
            return;
        }

        var p = e.GetPosition(this);

        if (IsContinuous)
        {
            double mainDelta = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? p.Y - _dragStartPointer.Y : p.X - _dragStartPointer.X;
            double crossDelta = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? p.X - _dragStartPointer.X : p.Y - _dragStartPointer.Y;

            ScrollOffset = ClampScrollOffset(_dragStartScrollOffset - mainDelta);

            if (ContinuousAxis == ReaderLayoutModel.Axis.Vertical)
            {
                PanOffsetX = ClampContinuousCrossAxisPan(_dragStartPanX + crossDelta);
            }
            else
            {
                PanOffsetY = ClampContinuousCrossAxisPan(_dragStartPanY + crossDelta);
            }

            e.Handled = true;
            return;
        }

        var (x, y) = ZoomPanMath.ClampPan(Bounds.Size, EffectivePixelSize(), ZoomLevel,
            _dragStartPanX + (p.X - _dragStartPointer.X), _dragStartPanY + (p.Y - _dragStartPointer.Y), FitMode, FitOnlyIfOversized);
        PanOffsetX = x;
        PanOffsetY = y;
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (e.InitialPressMouseButton is MouseButton.Right or MouseButton.Middle or MouseButton.XButton1 or MouseButton.XButton2)
        {
            return;
        }

        bool wasDragging = _isDragging;
        if (_isDragging)
        {
            e.Pointer.Capture(null);
        }

        _isDragging = false;

        if (wasDragging && !IsContinuous)
        {
            double pressMs = System.Diagnostics.Stopwatch.GetElapsedTime(_panPressTimestamp).TotalMilliseconds;
            if (PointerButtonPolicy.IsTap(e.GetPosition(this) - _dragStartPointer, pressMs) && HandleTapFromPan(_dragStartPointer, e.Pointer.Type, _panPressWasGuided))
            {
                e.Handled = true;
            }
        }

        if (wasDragging && IsContinuous)
        {
            double elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(_continuousPressTimestamp).TotalMilliseconds;
            var releasePoint = e.GetPosition(this);
            if (PointerButtonPolicy.IsTap(releasePoint - _dragStartPointer, elapsedMs))
            {
                HandleContinuousTap(releasePoint, e.Pointer.Type);
                e.Handled = true;
            }
        }

        if (e.Pointer.Type == PointerType.Touch && _touchPressPosition is { } start && !CanPan())
        {
            var end = e.GetPosition(this);
            var elapsed = DateTime.UtcNow - _touchPressTime;
            if (elapsed.TotalMilliseconds <= MaxFlickDurationMs
                && PageTurnGestureMath.ResolveFlick(end - start, IsPagedVertical, MinFlickDistance) is { } forward)
            {
                ExecuteTurn(forward);
                e.Handled = true;
            }
        }

        _touchPressPosition = null;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isDragging = false;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        if (IsContinuous)
        {
            HandleContinuousWheelScroll(e.Delta.Y);
            e.Handled = true;
            return;
        }

        if (CanPan() && !GuidedSteps)
        {
            bool quiet = NoteInput(ref _lastWheelTimestamp, WheelEdgeQuietMs);
            if (TryPanPaged(-(e.Delta.X * WheelPanStep), e.Delta.Y * WheelPanStep))
            {
                _wheelPageTurns.Reset();
            }
            else if (quiet)
            {
                int edgeTurn = _wheelPageTurns.Accumulate(WheelPageTurnAccumulator.ForwardScalar(e.Delta.X, e.Delta.Y));
                if (edgeTurn > 0)
                {
                    ExecuteTurn(forward: true);
                }
                else if (edgeTurn < 0)
                {
                    ExecuteTurn(forward: false);
                }
            }
        }
        else
        {
            int turn = _wheelPageTurns.Accumulate(WheelPageTurnAccumulator.ForwardScalar(e.Delta.X, e.Delta.Y));
            if (turn > 0)
            {
                ExecuteTurn(forward: true);
            }
            else if (turn < 0)
            {
                ExecuteTurn(forward: false);
            }
        }

        e.Handled = true;
    }

    private void OnPinch(object? sender, PinchEventArgs e)
    {
        if (!_pinchActive)
        {
            _pinchActive = true;
            _pinchStartOrigin = e.ScaleOrigin;
            _pinchStartTime = DateTime.UtcNow;
            _pinchStartZoom = ZoomLevel;

            if (IsContinuous)
            {
                double crossAxisPan = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? PanOffsetX : PanOffsetY;
                _pinchAnchorIdentity = ReaderLayoutModel.FindContinuousZoomAnchorIdentity(
                    EstimatedPageSizes(), ScrollOffset, ZoomLevel, crossAxisPan, Bounds.Size, ContinuousAxis,
                    _pinchStartOrigin, ContinuousMainAxisGap, IsContinuousReversed);
            }

            _isDragging = false;
        }

        _pinchLastOrigin = e.ScaleOrigin;
        _pinchLastScale = e.Scale;

        double minZoom = MinZoomLevel;
        double maxZoom = ZoomPanMath.MaxZoom;
        double newZoom = ZoomPanMath.ClampZoom(_pinchStartZoom * e.Scale, maxZoom, minZoom);
        ZoomLevel = newZoom;

        if (IsContinuous)
        {
            var (newScrollOffset, newCrossAxisPan) = ReaderLayoutModel.ResolveContinuousZoomAnchor(
                _pinchAnchorIdentity, EstimatedPageSizes(), Bounds.Size, ContinuousAxis,
                e.ScaleOrigin, newZoom, ContinuousMainAxisGap, IsContinuousReversed);

            ScrollOffset = ClampScrollOffset(newScrollOffset);
            if (ContinuousAxis == ReaderLayoutModel.Axis.Vertical)
            {
                PanOffsetX = ClampContinuousCrossAxisPan(newCrossAxisPan);
            }
            else
            {
                PanOffsetY = ClampContinuousCrossAxisPan(newCrossAxisPan);
            }
        }

        e.Handled = true;
    }

    private void OnPinchEnded(object? sender, PinchEndedEventArgs e)
    {
        if (!_pinchActive)
        {
            return;
        }

        if (!IsContinuous)
        {
            var delta = _pinchLastOrigin - _pinchStartOrigin;
            var elapsed = DateTime.UtcNow - _pinchStartTime;
            bool wasPrimarilyADrag = Math.Abs(_pinchLastScale - 1.0) < 0.15;
            if (wasPrimarilyADrag && elapsed.TotalMilliseconds <= MaxFlickDurationMs
                && PageTurnGestureMath.ResolveFlick(delta, IsPagedVertical, MinFlickDistance) is { } forward)
            {
                ExecuteTurn(forward);
            }
        }

        _pinchActive = false;
        e.Handled = true;
    }

    protected override void OnDoubleTapped(TappedEventArgs e)
    {
        base.OnDoubleTapped(e);
        if (!IsContinuous)
        {
            return;
        }

        ZoomLevel = ZoomPanMath.IsFit(ZoomLevel) ? ContinuousDoubleTapZoom : ZoomPanMath.FitZoom;
        if (ZoomLevel <= ZoomPanMath.FitZoom)
        {
            PanOffsetX = 0;
            PanOffsetY = 0;
        }

        e.Handled = true;
    }

    private void ToggleZoom(Point clickPoint)
    {
        if (!ZoomPanMath.IsFit(ZoomLevel))
        {
            ZoomLevel = ZoomPanMath.FitZoom;
            return;
        }

        var (x, y) = ZoomPanMath.PanToCenterOn(Bounds.Size, EffectivePixelSize(), ZoomPanMath.DoubleClickZoom, clickPoint, FitMode, FitOnlyIfOversized);
        ZoomLevel = ZoomPanMath.DoubleClickZoom;
        PanOffsetX = x;
        PanOffsetY = y;
    }

    private const double GamepadPanPixelsPerSecond = 900;

    private const double GamepadZoomRate = 1.5;

    private void GamepadAnalog(double x, double y, TimeSpan elapsed)
    {
        double pixels = GamepadPanPixelsPerSecond * elapsed.TotalSeconds;
        if (IsContinuous)
        {
            ApplyContinuousMove(x, y, pixels, pixels);
        }
        else if (Page is not null && CanPan())
        {
            ApplyPagedPan(x * pixels, y * pixels);
        }
    }

    private void GamepadZoom(double amount, TimeSpan elapsed)
    {
        double factor = Math.Exp(amount * GamepadZoomRate * elapsed.TotalSeconds);
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        if (IsContinuous)
        {
            double newZoom = ZoomPanMath.ClampZoom(ZoomLevel * factor, ContinuousMaxZoom, MinZoomLevel);
            double crossAxisPan = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? PanOffsetX : PanOffsetY;
            var (newScrollOffset, newCrossAxisPan) = ReaderLayoutModel.ComputeContinuousZoomAnchor(
                EstimatedPageSizes(), ScrollOffset, ZoomLevel, crossAxisPan, Bounds.Size, ContinuousAxis,
                centre, newZoom, ContinuousMainAxisGap, IsContinuousReversed);
            ZoomLevel = newZoom;
            ScrollOffset = ClampScrollOffset(newScrollOffset);
            if (ContinuousAxis == ReaderLayoutModel.Axis.Vertical)
            {
                PanOffsetX = ClampContinuousCrossAxisPan(newCrossAxisPan);
            }
            else
            {
                PanOffsetY = ClampContinuousCrossAxisPan(newCrossAxisPan);
            }

            return;
        }

        if (Page is null)
        {
            return;
        }

        double zoom = ZoomPanMath.ClampZoom(ZoomLevel * factor, ZoomPanMath.MaxZoom, MinZoomLevel);
        var (x, y) = ZoomPanMath.PanToKeepPointFixed(Bounds.Size, EffectivePixelSize(), ZoomLevel, new Point(PanOffsetX, PanOffsetY), centre, zoom, FitMode, FitOnlyIfOversized);
        ZoomLevel = zoom;
        PanOffsetX = x;
        PanOffsetY = y;
    }

    private void ApplyContinuousMove(double x, double y, double mainStep, double crossStep)
    {
        bool vertical = ContinuousAxis == ReaderLayoutModel.Axis.Vertical;
        double main = vertical ? y : x;
        double cross = vertical ? x : y;
        if (main != 0)
        {
            ScrollOffset = ClampScrollOffset(ScrollOffset + (main * mainStep));
        }

        if (cross != 0)
        {
            if (vertical)
            {
                PanOffsetX = ClampContinuousCrossAxisPan(PanOffsetX - (cross * crossStep));
            }
            else
            {
                PanOffsetY = ClampContinuousCrossAxisPan(PanOffsetY - (cross * crossStep));
            }
        }
    }

    private void ApplyPagedPan(double dx, double dy)
    {
        var (x, y) = ZoomPanMath.ClampPan(Bounds.Size, EffectivePixelSize(), ZoomLevel, PanOffsetX - dx, PanOffsetY - dy, FitMode, FitOnlyIfOversized);
        PanOffsetX = x;
        PanOffsetY = y;
    }

    private void HandleContinuousTap(Point point, PointerType pointerType) => InvokeTapZone(point, pointerType);

    private void InvokeTapZone(Point point, PointerType pointerType)
    {
        _tapPoint = point;
        RunTapAction(ResolveTapAction(point, pointerType));
    }

    private TapAction ResolveTapAction(Point point, PointerType pointerType)
    {
        var input = pointerType == PointerType.Mouse ? TapInput.Mouse : TapInput.Touch;
        bool rightToLeft = ReadingMode is ReadingMode.RightToLeft or ReadingMode.HorizontalContinuousRightToLeft;
        return IsContinuous
            ? TapZoneResolver.Resolve(point, Bounds.Size, ContinuousTapZoneLayout, ContinuousTapZoneInvert, input, TapZonesForMouse, rightToLeft, vertical: false, continuous: true)
            : TapZoneResolver.Resolve(point, Bounds.Size, PagedTapZoneLayout, PagedTapZoneInvert, input, TapZonesForMouse, rightToLeft, IsPagedVertical, continuous: false);
    }

    private long _panPressTimestamp;
    private bool _panPressWasGuided;

    private bool HandleTapFromPan(Point point, PointerType pointerType, bool guided)
    {
        var action = ResolveTapAction(point, pointerType);
        if (action == TapAction.None || (!guided && action != TapAction.Menu))
        {
            return false;
        }

        _tapPoint = point;
        RunTapAction(action);
        return true;
    }

    private void RunTapAction(TapAction action)
    {
        switch (action)
        {
            case TapAction.Menu:
                TryExecute(ToggleChromeCommand);
                break;
            case TapAction.Previous or TapAction.Next when IsContinuous:
            case TapAction.Left or TapAction.Right when IsContinuous:
                double screen = (ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Height : Bounds.Width) * ContinuousTapScrollFraction;
                ScrollOffset = ClampScrollOffset(ScrollOffset + (action is TapAction.Next or TapAction.Right ? screen : -screen));
                break;
            case TapAction.Previous:
                TapTurn(spatialForward: SpatialTurnsFlipped, () => ExecuteReadingOrderTurn(forward: false));
                break;
            case TapAction.Next:
                TapTurn(spatialForward: !SpatialTurnsFlipped, () => ExecuteReadingOrderTurn(forward: true));
                break;
            case TapAction.Left:
                TapTurn(spatialForward: false, () => ExecuteTurn(forward: false));
                break;
            case TapAction.Right:
                TapTurn(spatialForward: true, () => ExecuteTurn(forward: true));
                break;
        }
    }

    private const double ContinuousTapScrollFraction = 0.9;

    private static bool TryExecute(ICommand? command)
    {
        if (command?.CanExecute(null) != true)
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private static bool TryExecuteWithParameter(ICommand? command, object? parameter)
    {
        if (command?.CanExecute(parameter) != true)
        {
            return false;
        }

        command.Execute(parameter);
        return true;
    }

    private bool ExecuteDirectional(ICommand? command, PageTransitionDirection direction)
    {
        _pendingTransitionDirection = direction;
        return TryExecute(command);
    }
}
