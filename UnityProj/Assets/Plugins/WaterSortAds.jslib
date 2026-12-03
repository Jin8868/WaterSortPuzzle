mergeInto(LibraryManager.library, {
    $WaterSortAds: {
        // WeChat traffic ad config: both enabled flag and ad unit ID must be valid.
        hint: { enabled: true, unit: 'adunit-a9069d2334cca480', ad: null, ready: false, loading: false, timer: 0, refillTimer: 0 },
        undo: { enabled: true, unit: 'adunit-54ebd46916739cb4', ad: null, ready: false, loading: false, timer: 0, refillTimer: 0 },
        interstitial: { enabled: true, unit: 'adunit-0a26f5644680cd4b' },
        banner: { enabled: true, unit: 'adunit-bd64ef44c841a3ec' },
        rewardPlacementActive: null,
        rewardResult: 0,
        rewardPhase: 0,
        bannerAd: null,
        bannerRequested: false,
        bannerRetryAfterMs: 0,
        bannerWidth: 0,
        bannerHeight: 0,
        bannerTop: 0,
        bannerInset: 0,
        cachedWindowInfo: null,
        interstitialAd: null,
        interstitialReady: false,
        interstitialActive: false,
        interstitialLoading: false,
        interstitialShowPending: false,
        interstitialTimer: 0,
        selection: false,
        supported: function (slot, method) {
            return slot.enabled && slot.unit && typeof wx !== 'undefined' && typeof wx[method] === 'function';
        },
        rewardPlacement: function (slot) {
            return slot === 0 ? WaterSortAds.hint : WaterSortAds.undo;
        },
        ensureRewardAd: function (placement) {
            var ads = WaterSortAds;
            if (placement.ad) return placement.ad;
            if (!ads.supported(placement, 'createRewardedVideoAd')) return null;
            // Use multiton so hint and undo ad units each keep one dedicated long-lived instance.
            var ad = wx.createRewardedVideoAd({ adUnitId: placement.unit, multiton: true });
            placement.ad = ad;
            if (ad.offLoad) ad.offLoad();
            if (ad.offError) ad.offError();
            if (ad.offClose) ad.offClose();
            ad.onLoad(function () {
                if (placement.ad !== ad) return;
                placement.loading = false;
                placement.ready = true;
                clearTimeout(placement.timer);
                if (ads.rewardPlacementActive === placement) {
                    ads.showReward(placement);
                }
            });
            ad.onError(function () {
                if (placement.ad !== ad) return;
                placement.loading = false;
                placement.ready = false;
                clearTimeout(placement.timer);
                if (ads.rewardPlacementActive === placement) {
                    ads.endReward(placement, -2);
                }
            });
            ad.onClose(function (event) {
                if (placement.ad !== ad) return;
                placement.ready = false;
                if (ads.rewardPlacementActive === placement) {
                    ads.endReward(placement, event && event.isEnded === true ? 1 : -1);
                }
            });
            return ad;
        },
        showReward: function (placement) {
            var ads = WaterSortAds;
            if (!placement.ad || ads.rewardPlacementActive !== placement) return;
            placement.ready = false;
            // Phase 2 signals Unity popup to snap to 100% right before launching native video.
            ads.rewardPhase = 2;
            try {
                placement.ad.show().then(function () {
                    if (ads.rewardPlacementActive === placement) {
                        clearTimeout(placement.timer);
                        // Phase 3 signals Unity popup to close once native video is open.
                        ads.rewardPhase = 3;
                    }
                }).catch(function () {
                    if (ads.rewardPlacementActive === placement) ads.endReward(placement, -2);
                });
            } catch (error) {
                ads.endReward(placement, -2);
            }
        },
        endReward: function (placement, result) {
            var ads = WaterSortAds;
            if (!placement || ads.rewardPlacementActive !== placement) return;
            clearTimeout(placement.timer);
            ads.rewardPhase = 0;
            ads.rewardPlacementActive = null;
            ads.rewardResult = result;
            if (result === -2) ads.showRewardUnavailable();
        },
        destroyReward: function (placement) {
            clearTimeout(placement.timer);
            clearTimeout(placement.refillTimer);
            placement.timer = 0;
            placement.refillTimer = 0;
            placement.ready = false;
            placement.loading = false;
            var ad = placement.ad;
            placement.ad = null;
            if (ad && ad.destroy) {
                try { ad.destroy(); } catch (error) { }
            }
        },
        showRewardUnavailable: function () {
            var toastText = String.fromCharCode(
                0x89c6, 0x9891, 0x6682, 0x65f6, 0x4e0d, 0x53ef, 0x7528,
                0xff0c, 0x8bf7, 0x7a0d, 0x540e, 0x518d, 0x8bd5);
            wx.showToast({ title: toastText, icon: 'none' });
        },
        windowInfo: function (refresh) {
            var ads = WaterSortAds;
            if (!refresh && ads.cachedWindowInfo) return ads.cachedWindowInfo;
            ads.cachedWindowInfo = wx.getWindowInfo ? wx.getWindowInfo() : wx.getSystemInfoSync();
            return ads.cachedWindowInfo;
        },
        ensureBanner: function () {
            var ads = WaterSortAds;
            if (ads.bannerAd || !ads.supported(ads.banner, 'createBannerAd')) return;
            if (ads.bannerRetryAfterMs && Date.now() < ads.bannerRetryAfterMs) return;
            try {
                var info = ads.windowInfo();
                // Create banner off-screen once and reuse it with hide/show to avoid repeated createBannerAd lag.
                var ad = wx.createBannerAd({ adUnitId: ads.banner.unit,
                    style: { left: 0, top: info.windowHeight, width: Math.min(info.windowWidth, 360) } });
                ads.bannerAd = ad;
                var fail = function (err) {
                    if (err && err.errCode === 1004) {
                        ads.bannerRetryAfterMs = Date.now() + 20000;
                        console.log('[WaterSortAds] banner 1004 no-fill');
                    } else if (err) {
                        console.warn('[WaterSortAds] banner error', err.errCode || err.errMsg || err);
                    }
                    ads.endBanner(ad);
                };
                ad.onError(fail);
                ad.onResize(ads.measureBanner.bind(null, ad));
                ad.onLoad(ads.measureBanner.bind(null, ad));
                if (wx.onWindowResize && wx.offWindowResize) wx.onWindowResize(ads.resizeBannerWindow);
                ads.measureBanner(ad);
            } catch (error) { ads.endBanner(ads.bannerAd); }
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
            var info = ads.windowInfo(true);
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
            try { ad.destroy(); } catch (error) { }
        },
        endInterstitial: function (ad) {
            var ads = WaterSortAds;
            if (!ad || ads.interstitialAd !== ad) return;
            clearTimeout(ads.interstitialTimer);
            ads.interstitialAd = null;
            ads.interstitialReady = false;
            ads.interstitialActive = false;
            ads.interstitialLoading = false;
            try { ad.destroy(); } catch (error) { }
        },
        showInterstitialNow: function (ad) {
            var ads = WaterSortAds;
            if (ads.interstitialAd !== ad || ads.interstitialActive) return;
            ads.interstitialReady = false;
            ads.interstitialShowPending = false;
            ads.interstitialActive = true;
            ads.interstitialTimer = setTimeout(function () {
                if (ads.interstitialAd !== ad) {
                    ads.interstitialActive = false;
                    return;
                }
                try {
                    var fail = function () {
                        if (ads.interstitialAd !== ad) return;
                        clearTimeout(ads.interstitialTimer);
                        ads.interstitialActive = false;
                        ads.interstitialReady = false;
                    };
                    ads.interstitialTimer = setTimeout(fail, 5000);
                    ad.show().then(function () {
                        if (ads.interstitialAd === ad) clearTimeout(ads.interstitialTimer);
                    }).catch(fail);
                } catch (error) {
                    ads.interstitialActive = false;
                }
            }, 120);
        },
        loadInterstitial: function (showOnLoad) {
            var ads = WaterSortAds;
            if (ads.interstitialActive || !ads.supported(ads.interstitial, 'createInterstitialAd')) return;
            if (showOnLoad) ads.interstitialShowPending = true;
            if (ads.interstitialReady && ads.interstitialAd) {
                if (ads.interstitialShowPending) ads.showInterstitialNow(ads.interstitialAd);
                return;
            }
            if (ads.interstitialLoading) return;
            try {
                var ad = ads.interstitialAd;
                if (!ad) {
                    ad = wx.createInterstitialAd({ adUnitId: ads.interstitial.unit });
                    ads.interstitialAd = ad;
                    if (ad.onLoad) {
                        ad.onLoad(function () {
                            if (ads.interstitialAd !== ad || ads.interstitialActive) return;
                            clearTimeout(ads.interstitialTimer);
                            ads.interstitialLoading = false;
                            ads.interstitialReady = true;
                            if (ads.interstitialShowPending) ads.showInterstitialNow(ad);
                        });
                    }
                    ad.onError(function () {
                        if (ads.interstitialAd !== ad) return;
                        clearTimeout(ads.interstitialTimer);
                        ads.interstitialLoading = false;
                        ads.interstitialReady = false;
                        ads.interstitialActive = false;
                        ads.interstitialShowPending = false;
                    });
                    ad.onClose(function () {
                        if (ads.interstitialAd !== ad) return;
                        clearTimeout(ads.interstitialTimer);
                        ads.interstitialActive = false;
                        ads.interstitialReady = false;
                        ads.interstitialShowPending = false;
                    });
                }
                ads.interstitialLoading = true;
                clearTimeout(ads.interstitialTimer);
                ads.interstitialTimer = setTimeout(function () {
                    ads.interstitialLoading = false;
                    ads.interstitialShowPending = false;
                }, 12000);
                if (ad.load) {
                    ad.load().then(function () {
                        if (ads.interstitialAd !== ad || ads.interstitialActive) return;
                        clearTimeout(ads.interstitialTimer);
                        ads.interstitialLoading = false;
                        ads.interstitialReady = true;
                        if (ads.interstitialShowPending) ads.showInterstitialNow(ad);
                    }).catch(function () {
                        if (ads.interstitialAd !== ad) return;
                        clearTimeout(ads.interstitialTimer);
                        ads.interstitialLoading = false;
                        ads.interstitialReady = false;
                        ads.interstitialShowPending = false;
                    });
                }
            } catch (error) {
                ads.interstitialLoading = false;
                ads.interstitialReady = false;
                ads.interstitialShowPending = false;
            }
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
        if (ads.rewardPlacementActive || !ads.supported(placement, 'createRewardedVideoAd')) return 0;
        try {
            var ad = ads.ensureRewardAd(placement);
            if (!ad) return 0;
            ads.rewardPlacementActive = placement;
            ads.rewardResult = 0;
            ads.rewardPhase = 1;
            clearTimeout(placement.timer);
            placement.timer = setTimeout(function () {
                if (ads.rewardPlacementActive === placement) ads.endReward(placement, -2);
            }, 15000);
            if (placement.ready) {
                ads.showReward(placement);
            } else {
                if (!placement.loading) {
                    placement.loading = true;
                    ad.load().catch(function () {
                        placement.loading = false;
                        if (ads.rewardPlacementActive === placement) ads.endReward(placement, -2);
                    });
                }
            }
            return 1;
        } catch (error) {
            if (ads.rewardPlacementActive === placement) {
                ads.endReward(placement, -2);
            } else {
                ads.showRewardUnavailable();
            }
            return 0;
        }
    },
    WaterSortRewardResult__deps: ['$WaterSortAds'],
    WaterSortRewardResult: function () { return WaterSortAds.rewardResult; },
    WaterSortRewardPhase__deps: ['$WaterSortAds'],
    WaterSortRewardPhase: function () { return WaterSortAds.rewardPhase; },
    WaterSortRewardCancel__deps: ['$WaterSortAds'],
    WaterSortRewardCancel: function () { WaterSortAds.endReward(WaterSortAds.rewardPlacementActive, -1); },
    WaterSortAdSelection__deps: ['$WaterSortAds'],
    WaterSortAdSelection: function (visible) {
        var ads = WaterSortAds;
        if (ads.selection === !!visible) return;
        ads.selection = !!visible;
        if (!visible) {
            var previous = ads.bannerAd;
            if (previous) {
                previous.style.top = ads.windowInfo().windowHeight;
                try { previous.hide(); } catch (error) { ads.endBanner(previous); }
                ads.bannerRequested = false;
            }
            return;
        }
        if (ads.bannerAd) {
            ads.measureBanner(ads.bannerAd);
            return;
        }
        ads.ensureBanner();
    },
    WaterSortBannerInset__deps: ['$WaterSortAds'],
    WaterSortBannerInset: function (reserved) { return WaterSortAds.fitBanner(reserved); },
    WaterSortInterstitial__deps: ['$WaterSortAds'],
    WaterSortInterstitial: function () {
        WaterSortAds.loadInterstitial(true);
    },
    WaterSortInterstitialCancel__deps: ['$WaterSortAds'],
    WaterSortInterstitialCancel: function () {
        var ads = WaterSortAds;
        ads.interstitialShowPending = false;
        if (ads.interstitialActive) {
            clearTimeout(ads.interstitialTimer);
            ads.interstitialActive = false;
        }
    },
    WaterSortInterstitialActive__deps: ['$WaterSortAds'],
    WaterSortInterstitialActive: function () { return WaterSortAds.interstitialActive ? 1 : 0; },
    WaterSortCancelPreparation__deps: ['$WaterSortAds'],
    WaterSortCancelPreparation: function () {
        var ads = WaterSortAds;
        ads.interstitialShowPending = false;
        ads.rewardPhase = 0;
        ads.destroyReward(ads.hint);
        ads.destroyReward(ads.undo);
        ads.endBanner(ads.bannerAd);
        ads.endInterstitial(ads.interstitialAd);
    }
});
