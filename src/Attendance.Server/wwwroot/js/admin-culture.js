window.checkinCulture = {
    get: function () {
        return window.localStorage.getItem('checkin.culture');
    },
    browser: function () {
        return window.navigator.language || 'en-US';
    },
    set: function (culture) {
        window.localStorage.setItem('checkin.culture', culture);
        document.documentElement.lang = culture;
    }
};
