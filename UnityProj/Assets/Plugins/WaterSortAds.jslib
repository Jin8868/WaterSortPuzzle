mergeInto(LibraryManager.library, {
    $WaterSortAds: {
        // WeChat traffic ad config: both enabled flag and ad unit ID must be valid.
        hint: { enabled: true, unit: 'adunit-a9069d2334cca480', warm: null, refillTimer: 0 },
        undo: { enabled: true, unit: 'adunit-54ebd46916739cb4', warm: null, refillTimer: 0 },
        interstitial: { enabled: true, unit: 'adunit-0a26f5644680cd4b' },
        banner: { enabled: true, unit: 'adunit-bd64ef44c841a3ec' },
        rewardAd: null,
        rewardResult: 0,
        bannerAd: null,
        bannerRequested: false,
        bannerWidth: 0,
        bannerHeight: 0,
        bannerTop: 0,
        bannerInset: 0,
        interstitialAd: null,
        interstitialReady: false,
        interstitialActive: false,
        interstitialTimer: 0,
        bannerRelease: 0,
        preparing: false,
        prepareTimers: [],
        selection: false,
        supported: function (slot, method) {
            return slot.enabled && slot.unit && typeof wx !== 'undefined' && typeof wx[method] === 'function';
        },
        rewardPlacement: function (slot) {
            return slot === 0 ? WaterSortAds.hint : WaterSortAds.undo;
        },
        createReward: function (placement, slot) {
            return {
                ad: wx.createRewardedVideoAd({ adUnitId: placement.unit, multiton: true }),
                placement: placement,
                slot: slot,
                ready: false,
                timer: 0
            };
        },
        loadReward: function (request) {
            var ads = WaterSortAds;
            var fail = ads.rewardFailed.bind(null, request);
            try {
                request.ad.onClose(ads.rewardClosed.bind(null, request));
                request.ad.onError(fail);
                request.ad.load().then(ads.rewardLoaded.bind(null, request)).catch(fail);
            } catch (error) {
                fail();
            }
        },
        warmReward: function (slot) {
            var ads = WaterSortAds;
            var placement = ads.rewardPlacement(slot);
            if (placement.warm || (ads.rewardAd && ads.rewardAd.placement === placement)
                || !ads.supported(placement, 'createRewardedVideoAd')) return;
            try {
                var request = ads.createReward(placement, slot);
                placement.warm = request;
                request.timer = setTimeout(ads.rewardFailed.bind(null, request), 15000);
                ads.loadReward(request);
            } catch (error) {
                if (placement.warm) ads.rewardFailed(placement.warm);
            }
        },
        clearWarmRewards: function () {
            WaterSortAds.clearWarmReward(WaterSortAds.hint);
            WaterSortAds.clearWarmReward(WaterSortAds.undo);
        },
        clearWarmReward: function (placement) {
            clearTimeout(placement.refillTimer);
            placement.refillTimer = 0;
            if (placement.warm) WaterSortAds.rewardFailed(placement.warm);
        },
        refillReward: function (slot) {
            var ads = WaterSortAds;
            ads.rewardPlacement(slot).refillTimer = 0;
            if (ads.preparing === true) ads.warmReward(slot);
        },
        destroyReward: function (request) {
            clearTimeout(request.timer);
            if (request.ad.destroy) request.ad.destroy();
        },
        rewardFailed: function (request) {
            var ads = WaterSortAds;
            if (ads.rewardAd === request) {
                ads.endReward(request, -2);
            } else if (request.placement.warm === request) {
                request.placement.warm = null;
                ads.destroyReward(request);
            }
        },
        endReward: function (request, result) {
            var ads = WaterSortAds;
            if (!request || ads.rewardAd !== request) return;
            ads.rewardAd = null;
            ads.rewardResult = result;
            ads.destroyReward(request);
            if (ads.preparing === true) {
                clearTimeout(request.placement.refillTimer);
                request.placement.refillTimer = setTimeout(ads.refillReward.bind(null, request.slot), 1000);
            }
            if (result === -2) ads.showRewardUnavailable();
        },
        rewardClosed: function (request, event) {
            WaterSortAds.endReward(request, event && event.isEnded === true ? 1 : -1);
        },
        rewardLoaded: function (request) {
            var ads = WaterSortAds;
            if (ads.rewardAd === request) {
                ads.showReward(request);
            } else if (request.placement.warm === request) {
                request.ready = true;
                clearTimeout(request.timer);
            }
        },
        showReward: function (request) {
            var ads = WaterSortAds;
            var fail = ads.rewardFailed.bind(null, request);
            try {
                request.ad.show().then(ads.rewardShown.bind(null, request)).catch(fail);
            } catch (error) {
                fail();
            }
        },
        rewardShown: function (request) {
            if (WaterSortAds.rewardAd === request) clearTimeout(request.timer);
        },
        showRewardLoading: function () {
            var toastText = String.fromCharCode(
                0x89c6, 0x9891, 0x52a0, 0x8f7d, 0x4e2d, 0xff0c, 0x8bf7, 0x7a0d, 0x5019);
            wx.showToast({ title: toastText, icon: 'none' });
        },
        showRewardUnavailable: function () {
            var toastText = String.fromCharCode(
                0x89c6, 0x9891, 0x6682, 0x65f6, 0x4e0d, 0x53ef, 0x7528,
                0xff0c, 0x8bf7, 0x7a0d, 0x540e, 0x518d, 0x8bd5);
            wx.showToast({ title: toastText, icon: 'none' });
        },
        windowInfo: function () {
            return wx.getWindowInfo ? wx.getWindowInfo() : wx.getSystemInfoSync();
        },
        measureBanner: function (ad, size) {
            var ads = WaterSortAds;
            if (ads.bannerAd !== ad) return;
            var info = ads.windowInfo();
            // onResize reports WeChat logical pixels, which may differ from Unity render pixels.
            ads.bannerWidth = (size && size.width) || ads.bannerWidth || ad.style.realWidth;
            ads.bannerHeight = (size && size.height) || ads.bannerHeight || ad.style.realHeight;
            if (!(ads.bannerHeight > 0) || !(info.windowHeight > 0)) return;
            var bottom = info.safeArea ? Math.min(info.safeArea.bottom, info.windowHeight) : info.windowHeight;
            ads.bannerTop = Math.max(0, bottom - ads.bannerHeight);
            var inset = (info.windowHeight - ads.bannerTop) / info.windowHeight;
            if (ads.bannerInset !== inset) ad.style.top = info.windowHeight;
            ads.bannerInset = inset;
            ad.style.left = Math.max(0, (info.windowWidth - (ads.bannerWidth || ad.style.width)) / 2);
        },
        resizeBannerWindow: function () {
            var ads = WaterSortAds;
            var ad = ads.bannerAd;
            if (!ad) return;
            var info = ads.windowInfo();
            var width = Math.min(info.windowWidth, 360);
            if (ad.style.width !== width) {
                // Width changes affect banner height; wait for native resize callback before moving on-screen.
                ad.style.top = info.windowHeight;
                ads.bannerInset = 0;
                ads.bannerWidth = 0;
                ads.bannerHeight = 0;
                ad.style.width = width;
            } else {
                ads.measureBanner(ad);
            }
        },
        fitBanner: function (reserved) {
            var ads = WaterSortAds;
            var ad = ads.bannerAd;
            if (!ads.selection || !ad || !(ads.bannerInset > 0)) return 0;
            if (ads.interstitialActive) {
                if (ad.style.top === ads.bannerTop) ad.style.top = ads.windowInfo().windowHeight;
                return ads.bannerInset;
            }
            // Show only after Unity confirms reserved inset; keep off-screen while size is unconfirmed.
            if (reserved > 0 && reserved + 0.000001 >= ads.bannerInset) {
                if (ad.style.top !== ads.bannerTop) ad.style.top = ads.bannerTop;
                if (!ads.bannerRequested) {
                    ads.bannerRequested = true;
                    try { ad.show().catch(ads.endBanner.bind(null, ad)); }
                    catch (error) { ads.endBanner(ad); }
                }
            } else if (ad.style.top === ads.bannerTop) {
                ad.style.top = ads.windowInfo().windowHeight;
            }
            return ads.bannerInset;
        },
        endBanner: function (ad) {
            var ads = WaterSortAds;
            if (!ad || ads.bannerAd !== ad) return;
            ads.bannerAd = null;
            ads.bannerRequested = false;
            ads.bannerWidth = 0;
            ads.bannerHeight = 0;
            ads.bannerInset = 0;
            if (wx.offWindowResize) wx.offWindowResize(ads.resizeBannerWindow);
            ad.destroy();
        },
        endInterstitial: function (ad) {
            var ads = WaterSortAds;
            if (!ad || ads.interstitialAd !== ad) return;
            clearTimeout(ads.interstitialTimer);
            ads.interstitialAd = null;
            ads.interstitialReady = false;
            ads.interstitialActive = false;
            try { ad.destroy(); } catch (error) { }
        },
        warmInterstitial: function () {
            var ads = WaterSortAds;
            if (!ads.preparing || ads.interstitialAd || !ads.supported(ads.interstitial, 'createInterstitialAd')) return;
            try {
                var ad = wx.createInterstitialAd({ adUnitId: ads.interstitial.unit });
                ads.interstitialAd = ad;
                var ready = function () {
                    if (ads.interstitialAd !== ad || ads.interstitialActive) return;
                    clearTimeout(ads.interstitialTimer);
                    ads.interstitialReady = true;
                };
                var fail = ads.endInterstitial.bind(null, ad);
                ad.onError(fail);
                ad.onClose(function () {
                    if (ads.interstitialAd !== ad) return;
                    ads.endInterstitial(ad);
                    if (ads.preparing) ads.scheduleWarm(ads.warmInterstitial, 750);
                });
                ads.interstitialTimer = setTimeout(fail, 12000);
                if (ad.onLoad) ad.onLoad(ready);
                if (ad.load) ad.load().then(ready).catch(fail);
            } catch (error) { ads.endInterstitial(ads.interstitialAd); }
        },
        scheduleWarm: function (action, delay) {
            var ads = WaterSortAds;
            var timer = setTimeout(function () {
                var index = ads.prepareTimers.indexOf(timer);
                if (index >= 0) ads.prepareTimers.splice(index, 1);
                if (ads.preparing) action();
            }, delay);
            ads.prepareTimers.push(timer);
        }
    },
    WaterSortAdCapabilities__deps: ['$WaterSortAds'],
    WaterSortAdCapabilities: function () {
        var ads = WaterSortAds;
        return (ads.supported(ads.hint, 'createRewardedVideoAd') ? 1 : 0)
            | (ads.supported(ads.undo, 'createRewardedVideoAd') ? 8 : 0)
            | (ads.supported(ads.interstitial, 'createInterstitialAd') ? 2 : 0)
            | (ads.supported(ads.banner, 'createBannerAd') ? 4 : 0);
    },
    WaterSortRewardStart__deps: ['$WaterSortAds'],
    WaterSortRewardStart: function (slot) {
        var ads = WaterSortAds;
        var placement = ads.rewardPlacement(slot);
        if (ads.rewardAd || !ads.supported(placement, 'createRewardedVideoAd')) return 0;
        try {
            var warmed = placement.warm;
            var request = warmed || ads.createReward(placement, slot);
            placement.warm = null;
            clearTimeout(request.timer);
            ads.rewardAd = request;
            ads.rewardResult = 0;
            request.timer = setTimeout(ads.rewardFailed.bind(null, request), 15000);
            if (request.ready) {
                ads.showReward(request);
            } else {
                ads.showRewardLoading();
                if (!warmed) ads.loadReward(request);
            }
            return 1;
        } catch (error) {
            if (ads.rewardAd) {
                ads.endReward(ads.rewardAd, -2);
            } else {
                ads.showRewardUnavailable();
            }
            return 0;
        }
    },
    WaterSortRewardResult__deps: ['$WaterSortAds'],
    WaterSortRewardResult: function () { return WaterSortAds.rewardResult; },
    WaterSortRewardCancel__deps: ['$WaterSortAds'],
    WaterSortRewardCancel: function () { WaterSortAds.endReward(WaterSortAds.rewardAd, -1); },
    WaterSortAdSelection__deps: ['$WaterSortAds'],
    WaterSortAdSelection: function (visible) {
        var ads = WaterSortAds;
        if (ads.selection === !!visible) return;
        ads.selection = !!visible;
        clearTimeout(ads.bannerRelease);
        if (!visible) {
            var previous = ads.bannerAd;
            if (previous) {
                previous.style.top = ads.windowInfo().windowHeight;
                try { previous.hide(); } catch (error) { ads.endBanner(previous); }
                ads.bannerRequested = false;
                ads.bannerRelease = setTimeout(ads.endBanner.bind(null, previous), 20000);
            }
            return;
        }
        if (ads.bannerAd) {
            ads.resizeBannerWindow();
            return;
        }
        if (!ads.supported(ads.banner, 'createBannerAd')) return;
        try {
            var info = ads.windowInfo();
            var ad = wx.createBannerAd({ adUnitId: ads.banner.unit,
                style: { left: 0, top: info.windowHeight, width: Math.min(info.windowWidth, 360) } });
            ads.bannerAd = ad;
            var fail = ads.endBanner.bind(null, ad);
            ad.onError(fail);
            ad.onResize(ads.measureBanner.bind(null, ad));
            ad.onLoad(ads.measureBanner.bind(null, ad));
            if (wx.onWindowResize && wx.offWindowResize) wx.onWindowResize(ads.resizeBannerWindow);
            ads.measureBanner(ad);
        } catch (error) { ads.endBanner(ads.bannerAd); }
    },
    WaterSortBannerInset__deps: ['$WaterSortAds'],
    WaterSortBannerInset: function (reserved) { return WaterSortAds.fitBanner(reserved); },
    WaterSortInterstitial__deps: ['$WaterSortAds'],
    WaterSortInterstitial: function () {
        var ads = WaterSortAds;
        if (!ads.interstitialReady || ads.interstitialActive) {
            if (!ads.interstitialAd && ads.preparing) ads.scheduleWarm(ads.warmInterstitial, 750);
            return;
        }
        var ad = ads.interstitialAd;
        ads.interstitialReady = false;
        ads.interstitialActive = true;
        ads.interstitialTimer = setTimeout(function () {
            if (ads.interstitialAd !== ad) return;
            try {
                var fail = ads.endInterstitial.bind(null, ad);
                ads.interstitialTimer = setTimeout(fail, 5000);
                ad.show().then(function () {
                    if (ads.interstitialAd === ad) clearTimeout(ads.interstitialTimer);
                }).catch(fail);
            } catch (error) { ads.endInterstitial(ad); }
        }, 120);
    },
    WaterSortInterstitialCancel__deps: ['$WaterSortAds'],
    WaterSortInterstitialCancel: function () {
        if (WaterSortAds.interstitialActive) WaterSortAds.endInterstitial(WaterSortAds.interstitialAd);
    },
    WaterSortInterstitialActive__deps: ['$WaterSortAds'],
    WaterSortInterstitialActive: function () { return WaterSortAds.interstitialActive ? 1 : 0; },
    WaterSortPrepareGameplayAds__deps: ['$WaterSortAds'],
    WaterSortPrepareGameplayAds: function () {
        var ads = WaterSortAds;
        if (ads.preparing) {
            if (!ads.interstitialAd) ads.scheduleWarm(ads.warmInterstitial, 750);
            return;
        }
        ads.preparing = true;
        ads.scheduleWarm(ads.warmReward.bind(null, 0), 750);
        ads.scheduleWarm(ads.warmInterstitial, 1400);
        ads.scheduleWarm(ads.warmReward.bind(null, 1), 2200);
    },
    WaterSortCancelPreparation__deps: ['$WaterSortAds'],
    WaterSortCancelPreparation: function () {
        var ads = WaterSortAds;
        ads.preparing = false;
        ads.prepareTimers.forEach(function (timer) { clearTimeout(timer); });
        ads.prepareTimers = [];
        ads.clearWarmRewards();
        if (!ads.interstitialActive) ads.endInterstitial(ads.interstitialAd);
    }
});
