mergeInto(LibraryManager.library, {
    $WaterSortAds: {
        // WeChat traffic ad config: both enabled flag and ad unit ID must be valid.
        rewarded: { enabled: false, unit: '' },
        interstitial: { enabled: false, unit: '' },
        banner: { enabled: false, unit: '' },
        rewardAd: null,
        rewardResult: 0,
        rewardTimer: 0,
        bannerAd: null,
        bannerRequested: false,
        bannerWidth: 0,
        bannerHeight: 0,
        bannerTop: 0,
        bannerInset: 0,
        interstitialAd: null,
        lastInterstitial: 0,
        selection: false,
        supported: function (slot, method) {
            return slot.enabled && slot.unit && typeof wx !== 'undefined' && typeof wx[method] === 'function';
        },
        endReward: function (ad, result) {
            if (WaterSortAds.rewardAd !== ad) return;
            WaterSortAds.rewardAd = null;
            WaterSortAds.rewardResult = result;
            clearTimeout(WaterSortAds.rewardTimer);
            if (ad && ad.destroy) ad.destroy();
            if (result === -2) {
                var toastText = String.fromCharCode.apply(null, [
                    0x89c6, 0x9891, 0x6682, 0x65f6, 0x4e0d, 0x53ef,
                    0x7528, 0xff0c, 0x8bf7, 0x7a0d, 0x540e, 0x518d, 0x8bd5
                ]);
                wx.showToast({ title: toastText, icon: 'none' });
            }
        },
        rewardClosed: function (ad, event) {
            WaterSortAds.endReward(ad, event && event.isEnded === true ? 1 : -1);
        },
        showReward: function (ad) {
            if (WaterSortAds.rewardAd !== ad) return;
            return ad.show().then(WaterSortAds.rewardShown.bind(null, ad));
        },
        rewardShown: function (ad) {
            if (WaterSortAds.rewardAd === ad) clearTimeout(WaterSortAds.rewardTimer);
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
            if (!ad || !(ads.bannerInset > 0)) return 0;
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
            if (WaterSortAds.interstitialAd !== ad) return;
            WaterSortAds.interstitialAd = null;
            if (ad) ad.destroy();
        },
        showInterstitial: function (ad) {
            if (!WaterSortAds.selection || WaterSortAds.interstitialAd !== ad) return;
            return ad.show();
        }
    },
    WaterSortAdCapabilities__deps: ['$WaterSortAds'],
    WaterSortAdCapabilities: function () {
        var ads = WaterSortAds;
        return (ads.supported(ads.rewarded, 'createRewardedVideoAd') ? 1 : 0)
            | (ads.supported(ads.interstitial, 'createInterstitialAd') ? 2 : 0)
            | (ads.supported(ads.banner, 'createBannerAd') ? 4 : 0);
    },
    WaterSortRewardStart__deps: ['$WaterSortAds'],
    WaterSortRewardStart: function () {
        var ads = WaterSortAds;
        if (ads.rewardAd || !ads.supported(ads.rewarded, 'createRewardedVideoAd')) return 0;
        try {
            var ad = wx.createRewardedVideoAd({ adUnitId: ads.rewarded.unit, multiton: true });
            ads.rewardAd = ad;
            ads.rewardResult = 0;
            var fail = ads.endReward.bind(null, ad, -2);
            ad.onClose(ads.rewardClosed.bind(null, ad));
            ad.onError(fail);
            ads.rewardTimer = setTimeout(fail, 15000);
            ad.load().then(ads.showReward.bind(null, ad)).catch(fail);
            return 1;
        } catch (error) {
            ads.endReward(ads.rewardAd, -2);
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
        if (!visible) {
            ads.endBanner(ads.bannerAd);
            ads.endInterstitial(ads.interstitialAd);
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
        if (!ads.selection || ads.interstitialAd || !ads.supported(ads.interstitial, 'createInterstitialAd')
            || Date.now() - ads.lastInterstitial < 180000) return;
        try {
            var ad = wx.createInterstitialAd({ adUnitId: ads.interstitial.unit });
            ads.interstitialAd = ad;
            ads.lastInterstitial = Date.now();
            var finish = ads.endInterstitial.bind(null, ad);
            ad.onError(finish);
            ad.onClose(finish);
            ad.load().then(ads.showInterstitial.bind(null, ad)).catch(finish);
        } catch (error) { ads.endInterstitial(ads.interstitialAd); }
    }
});
