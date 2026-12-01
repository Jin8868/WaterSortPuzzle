mergeInto(LibraryManager.library, {
    $WaterSortClub: {
        busy: false,
        page: null,
        links: [
            '-SSEykJvFV3pORt5kTNpS5O04oZJHOIoIuZOHL8Y0f0OJDOIfq558cE2ko0lCafLGLO4NSw_7TXF6LTiGy_URUiQWpgXP4nDQX6YeDtJC69Q1IJCSn_uonO-5xzAI-C43Obwg17wiql5jqhLWU5dDCGc9DAxcBwXlg9r9twdkJP9MjkF4I9XHSBtugAG3dbXwmpny2cQ3UTN9Kf737Xn6_BHpa3wBvhlVSiw63-gF2YXN6xqrwhzhEzhuXzNQMDTR_FgW5LV8r7x7wQdIrgUhjuWoyviWhrc9MeyZo6bLQFNve33raOapvcXTDBripXHcpSQIWrPzxnCzkVRHivgQw',
            'FM09ILkjlQxM0OIigsWiuGIdFe7FV0HoNKXS8V9PYRENdv0-WRmJbXLSgqCbb5ApMquzEt-zMrDCQK5H13m38h0qhK_jL6IcncyjO3Wjf3p7gQKSkntS_kbexN0Q9sG4AfY0_2ykkbcKowKOMyXSiRHwPMf1IDxe58m9OlDEPBrwCljBXmW4R9cywCpmDBZdB1IAbHTyrSIpVOBf2InEwnbKIwpM4689_LnhUc3otnEQhIlwLi960d4mnx_v6Ef4qQgHU7JDN2uFOn_GBmTWdSGpOIHCQMtvHd3WimziHJXJ2j7ot3Z4Xn99uCOExjZfekV_6GKgFAzaCUF6fZTPC4LoE-QjIbjzhdyu24IQkMAZ9Hs09SyuS0EQXxHe84gfuhTWyMxP_ZrhTSTH9vpucg'
        ],
        close: function () {
            if (typeof wx !== 'undefined' && typeof wx.offShow === 'function') {
                wx.offShow(WaterSortClub.close);
            }
            var page = WaterSortClub.page;
            WaterSortClub.page = null;
            WaterSortClub.busy = false;
            if (page) page.destroy();
        },
        failed: function (error) {
            WaterSortClub.close();
            console.warn('[WaterSortGameClub]', error && (error.errCode || error.errMsg));
            var failTitle = String.fromCharCode.apply(null, [
                0x6e38, 0x620f, 0x5708, 0x6682, 0x65f6, 0x65e0, 0x6cd5, 0x6253, 0x5f00
            ]);
            wx.showToast({ title: failTitle, icon: 'none' });
        },
        choose: function (choice) {
            try {
                if (WaterSortClub.page) {
                    WaterSortClub.page.destroy();
                    WaterSortClub.page = null;
                }
                var page = wx.createPageManager();
                WaterSortClub.page = page;
                if (typeof page.on === 'function') {
                    page.on('onClose', WaterSortClub.close);
                }
                page.load({ openlink: WaterSortClub.links[choice.tapIndex] })
                    .then(WaterSortClub.show).catch(WaterSortClub.failed);
            } catch (error) {
                WaterSortClub.failed(error);
            }
        },
        shown: function () {
            WaterSortClub.busy = false;
            if (typeof wx !== 'undefined' && typeof wx.onShow === 'function') {
                wx.offShow(WaterSortClub.close);
                wx.onShow(WaterSortClub.close);
            }
        },
        show: function () {
            if (!WaterSortClub.page) {
                WaterSortClub.busy = false;
                return;
            }
            return WaterSortClub.page.show().then(WaterSortClub.shown);
        },
        dismiss: function (error) {
            if (error && /cancel/i.test(error.errMsg || '')) WaterSortClub.close();
            else WaterSortClub.failed(error);
        }
    },
    WaterSortGameClubAvailable: function () {
        return typeof wx !== 'undefined' && typeof wx.createPageManager === 'function'
            && typeof wx.showActionSheet === 'function' ? 1 : 0;
    },
    WaterSortOpenGameClub__deps: ['$WaterSortClub'],
    WaterSortOpenGameClub: function () {
        if (WaterSortClub.busy) return;
        WaterSortClub.busy = true;
        try {
            var enterLabel = String.fromCharCode.apply(null, [0x8fdb, 0x5165, 0x6e38, 0x620f, 0x5708]);
            var recommendLabel = String.fromCharCode.apply(null, [0x6e38, 0x620f, 0x5708, 0x63a8, 0x8350]);
            wx.showActionSheet({
                itemList: [enterLabel, recommendLabel],
                success: WaterSortClub.choose,
                fail: WaterSortClub.dismiss
            });
        } catch (error) {
            WaterSortClub.failed(error);
        }
    }
});
