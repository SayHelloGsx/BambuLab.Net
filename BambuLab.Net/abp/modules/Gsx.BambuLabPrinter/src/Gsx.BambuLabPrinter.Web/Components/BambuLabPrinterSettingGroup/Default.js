(function ($) {
    function init() {
        if (window.__bambuLabPrinterSettingsBound) {
            return;
        }
        window.__bambuLabPrinterSettingsBound = true;

        $(document).on('change', '#BambuAutoTurnOffLedAfterFinish', function () {
            var enabled = $(this).is(':checked');
            $('#BambuAutoTurnOffLedDelayMinutes').prop('disabled', !enabled);
        });

        $(document).on('submit', '#BambuLabPrinterSettingsForm', function (event) {
            event.preventDefault();

            var enabled = $('#BambuAutoTurnOffLedAfterFinish').is(':checked');
            var rawMinutes = parseInt($('#BambuAutoTurnOffLedDelayMinutes').val(), 10);
            var delayMinutes = Number.isNaN(rawMinutes) ? 5 : Math.min(1440, Math.max(0, rawMinutes));
            $('#BambuAutoTurnOffLedDelayMinutes').val(delayMinutes);

            var $btn = $('#BtnSaveBambuLabPrinterSettings');
            $btn.prop('disabled', true);

            abp.ajax({
                url: abp.appPath + 'api/bambulab-printer/settings',
                type: 'PUT',
                data: JSON.stringify({
                    autoTurnOffLedAfterFinish: enabled,
                    autoTurnOffLedDelayMinutes: delayMinutes
                })
            }).done(function () {
                $(document).trigger('AbpSettingSaved');
            }).always(function () {
                $btn.prop('disabled', false);
            });
        });
    }

    $(function () {
        init();
    });
})(jQuery);
