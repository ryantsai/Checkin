using Microsoft.JSInterop;

namespace Attendance.Kiosk.Services;

public interface IKioskLocalizer
{
    string LanguageCode { get; }

    string this[string key] { get; }

    string Format(string key, params object?[] arguments);

    event Action? Changed;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task SetLanguageAsync(string languageCode, CancellationToken cancellationToken = default);
}

/// <summary>Small, deterministic resource boundary for the kiosk's three supported locales.</summary>
public sealed class KioskLocalizer(IJSRuntime jsRuntime) : IKioskLocalizer
{
    private const string DefaultLanguage = "en";
    private static readonly string[] SupportedLanguages = ["en", "zh-TW", "ja-JP"];

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Resources =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["page_title"] = "Check-in · Checkpoint",
                ["language"] = "Language",
                ["language_en"] = "English",
                ["language_zh_tw"] = "繁體中文",
                ["language_ja_jp"] = "日本語",
                ["attendance_kiosk"] = "Attendance kiosk",
                ["manual_entry"] = "Manual entry",
                ["check_in_out"] = "CHECK IN · CHECK OUT",
                ["tap_card"] = "Tap your card",
                ["tap_hint"] = "Hold your employee card near the reader.\nNo buttons needed.",
                ["simulate_card"] = "Simulate card",
                ["kiosk_information"] = "Kiosk information",
                ["today"] = "TODAY",
                ["at_a_glance"] = "At a glance",
                ["reader"] = "Reader",
                ["central"] = "Central",
                ["queue"] = "Queue",
                ["roster"] = "Roster",
                ["clear"] = "Clear",
                ["queue_waiting"] = "{0} waiting",
                ["needs_refresh"] = "Needs refresh",
                ["ready"] = "Ready",
                ["private_by_default"] = "Private by default",
                ["private_hint"] = "Names are shortened on this public screen. Full attendance details stay in the admin app.",
                ["sync_roster"] = "Sync roster",
                ["refresh_status"] = "Refresh status",
                ["roster_sync_requested"] = "Roster sync requested.",
                ["roster_sync_failed"] = "Roster sync could not be started.",
                ["kiosk_status"] = "KIOSK STATUS",
                ["reader_not_connected"] = "Reader not connected",
                ["storage_unavailable"] = "Local storage is unavailable",
                ["reader_update_required"] = "Reader service needs an update",
                ["reader_unavailable"] = "Reader service unavailable",
                ["reader_unavailable_message"] = "The kiosk cannot reach the local reader service. Check that it is running, then try again.",
                ["reader_not_connected_message"] = "Cards cannot be read right now. Check the reader connection, then try again.",
                ["storage_unavailable_message"] = "Attendance cannot be confirmed until the reader service can write its local queue.",
                ["reader_update_message"] = "This kiosk and reader service do not speak the same protocol.",
                ["reader_update_hint"] = "Ask your administrator to update the reader service and kiosk together.",
                ["try_again"] = "Try again",
                ["operator_entry"] = "OPERATOR ENTRY",
                ["find_employee"] = "Find an employee",
                ["close_manual_entry"] = "Close manual entry",
                ["search_employee_label"] = "Search by employee name or team",
                ["search_name_team"] = "Search name or team",
                ["search"] = "Search",
                ["no_matching_employees"] = "No matching employees.",
                ["employees"] = "Employees",
                ["employee"] = "Employee",
                ["check_in"] = "Check in",
                ["check_out"] = "Check out",
                ["manual_saved_hint"] = "Manual entry is saved through the reader service.",
                ["one_moment"] = "ONE MOMENT",
                ["saving_attendance"] = "Saving your attendance",
                ["saving_attendance_hint"] = "The reader is committing this scan locally.",
                ["scan_ready"] = "READY",
                ["card_all_you_need"] = "Your card is all you need",
                ["scan_ready_hint"] = "Tap once. We’ll show a confirmation here.",
                ["synchronized"] = "SYNCHRONIZED",
                ["saved_locally"] = "SAVED LOCALLY",
                ["card_not_recognized_caps"] = "CARD NOT RECOGNIZED",
                ["needs_attention"] = "NEEDS ATTENTION",
                ["not_recorded"] = "NOT RECORDED",
                ["scan_result"] = "SCAN RESULT",
                ["card_not_recognized"] = "Card not recognized",
                ["ask_for_help"] = "Please ask for help",
                ["attendance_not_recorded"] = "Attendance not recorded",
                ["scan_complete"] = "Scan complete",
                ["saved_on_kiosk"] = "Saved on this kiosk",
                ["not_saved"] = "Not saved",
                ["service_unavailable"] = "Service unavailable",
                ["connected"] = "Connected",
                ["not_connected"] = "Not connected",
                ["unavailable"] = "Unavailable",
                ["checking"] = "Checking",
                ["online"] = "Online",
                ["offline"] = "Offline",
                ["page_not_found"] = "Page not found · Checkpoint",
                ["checkpoint_kiosk"] = "CHECKPOINT KIOSK",
                ["page_unavailable"] = "That page is not available here.",
                ["return_to_checkin"] = "Return to the check-in screen to continue.",
                ["back_to_checkin"] = "Back to check-in",
                ["status_starting"] = "Kiosk is starting.",
                ["status_ready"] = "Reader ready for a card.",
                ["status_degraded"] = "Reader is ready. Central synchronization is delayed.",
                ["status_pairing"] = "Reader service is pairing.",
                ["status_reader_unavailable"] = "Reader is unavailable.",
                ["status_storage_unavailable"] = "Local storage is unavailable.",
                ["status_upgrade_required"] = "Reader service update required.",
                ["status_discovering"] = "Looking for the reader service.",
                ["saved_waiting_network"] = "Saved on this kiosk. Waiting for network.",
                ["attendance_synchronized"] = "Attendance synchronized.",
                ["manual_save_failed"] = "The reader service could not save this entry.",
                ["scan_save_failed"] = "This scan could not be saved on the kiosk.",
                ["unknown_card_help"] = "This card is not recognized. Please ask an operator for help.",
                ["reader_service_unavailable"] = "Scanning is unavailable. Retry when the reader service is ready.",
                ["test_scan_failed"] = "The test scan could not be recorded.",
                ["roster_unavailable"] = "Roster is not available on this kiosk."
            },
            ["zh-TW"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["page_title"] = "簽到 · Checkpoint",
                ["language"] = "語言",
                ["language_en"] = "English",
                ["language_zh_tw"] = "繁體中文",
                ["language_ja_jp"] = "日本語",
                ["attendance_kiosk"] = "出勤簽到機",
                ["manual_entry"] = "手動登錄",
                ["check_in_out"] = "簽到 · 簽退",
                ["tap_card"] = "請感應卡片",
                ["tap_hint"] = "請將員工卡靠近讀卡機。\n不需要按鈕。",
                ["simulate_card"] = "模擬感應",
                ["kiosk_information"] = "簽到機資訊",
                ["today"] = "今日",
                ["at_a_glance"] = "概覽",
                ["reader"] = "讀卡機",
                ["central"] = "中央系統",
                ["queue"] = "佇列",
                ["roster"] = "名冊",
                ["clear"] = "無待處理",
                ["queue_waiting"] = "{0} 筆等待",
                ["needs_refresh"] = "需要更新",
                ["ready"] = "就緒",
                ["private_by_default"] = "預設保護隱私",
                ["private_hint"] = "公開畫面僅顯示簡短姓名，完整出勤資訊留在管理系統。",
                ["sync_roster"] = "同步名冊",
                ["refresh_status"] = "更新狀態",
                ["roster_sync_requested"] = "已要求同步名冊。",
                ["roster_sync_failed"] = "無法啟動名冊同步。",
                ["kiosk_status"] = "簽到機狀態",
                ["reader_not_connected"] = "讀卡機未連線",
                ["storage_unavailable"] = "本機儲存不可用",
                ["reader_update_required"] = "讀卡服務需要更新",
                ["reader_unavailable"] = "讀卡服務無法使用",
                ["reader_unavailable_message"] = "簽到機無法連線本機讀卡服務，請確認服務正在執行後再試。",
                ["reader_not_connected_message"] = "目前無法讀取卡片，請檢查讀卡機連線後再試。",
                ["storage_unavailable_message"] = "讀卡服務可寫入本機佇列前，無法確認出勤。",
                ["reader_update_message"] = "簽到機與讀卡服務的通訊協定不相容。",
                ["reader_update_hint"] = "請管理員同時更新讀卡服務與簽到機。",
                ["try_again"] = "再試一次",
                ["operator_entry"] = "操作員登錄",
                ["find_employee"] = "尋找員工",
                ["close_manual_entry"] = "關閉手動登錄",
                ["search_employee_label"] = "依姓名或團隊搜尋",
                ["search_name_team"] = "搜尋姓名或團隊",
                ["search"] = "搜尋",
                ["no_matching_employees"] = "找不到相符的員工。",
                ["employees"] = "員工",
                ["employee"] = "員工",
                ["check_in"] = "簽到",
                ["check_out"] = "簽退",
                ["manual_saved_hint"] = "手動登錄會透過讀卡服務儲存。",
                ["one_moment"] = "請稍候",
                ["saving_attendance"] = "正在儲存出勤",
                ["saving_attendance_hint"] = "讀卡服務正在將感應記錄儲存至本機。",
                ["scan_ready"] = "就緒",
                ["card_all_you_need"] = "感應卡片即可",
                ["scan_ready_hint"] = "感應一次，確認結果會顯示在這裡。",
                ["synchronized"] = "已同步",
                ["saved_locally"] = "已儲存至本機",
                ["card_not_recognized_caps"] = "無法識別卡片",
                ["needs_attention"] = "需要注意",
                ["not_recorded"] = "未記錄",
                ["scan_result"] = "感應結果",
                ["card_not_recognized"] = "無法識別卡片",
                ["ask_for_help"] = "請洽詢工作人員",
                ["attendance_not_recorded"] = "出勤未記錄",
                ["scan_complete"] = "感應完成",
                ["saved_on_kiosk"] = "已儲存於此簽到機",
                ["not_saved"] = "未儲存",
                ["service_unavailable"] = "服務無法使用",
                ["connected"] = "已連線",
                ["not_connected"] = "未連線",
                ["unavailable"] = "無法使用",
                ["checking"] = "檢查中",
                ["online"] = "線上",
                ["offline"] = "離線",
                ["page_not_found"] = "找不到頁面 · Checkpoint",
                ["checkpoint_kiosk"] = "CHECKPOINT 簽到機",
                ["page_unavailable"] = "此頁面目前無法使用。",
                ["return_to_checkin"] = "返回簽到畫面以繼續。",
                ["back_to_checkin"] = "返回簽到",
                ["status_starting"] = "簽到機啟動中。",
                ["status_ready"] = "讀卡機已就緒，請感應卡片。",
                ["status_degraded"] = "讀卡機已就緒，中央同步延遲。",
                ["status_pairing"] = "讀卡服務配對中。",
                ["status_reader_unavailable"] = "讀卡服務無法使用。",
                ["status_storage_unavailable"] = "本機儲存無法使用。",
                ["status_upgrade_required"] = "需要更新讀卡服務。",
                ["status_discovering"] = "正在尋找讀卡服務。",
                ["saved_waiting_network"] = "已儲存於此簽到機，等待網路。",
                ["attendance_synchronized"] = "出勤已同步。",
                ["manual_save_failed"] = "讀卡服務無法儲存此登錄。",
                ["scan_save_failed"] = "此感應無法儲存於簽到機。",
                ["unknown_card_help"] = "無法識別此卡，請洽詢工作人員。",
                ["reader_service_unavailable"] = "讀卡服務尚未就緒，暫時無法掃描。",
                ["test_scan_failed"] = "無法記錄測試感應。",
                ["roster_unavailable"] = "此簽到機無法使用名冊。"
            },
            ["ja-JP"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["page_title"] = "出退勤 · Checkpoint",
                ["language"] = "言語",
                ["language_en"] = "English",
                ["language_zh_tw"] = "繁體中文",
                ["language_ja_jp"] = "日本語",
                ["attendance_kiosk"] = "出退勤キオスク",
                ["manual_entry"] = "手動入力",
                ["check_in_out"] = "出勤 · 退勤",
                ["tap_card"] = "カードをかざしてください",
                ["tap_hint"] = "社員カードをリーダーに近づけてください。\nボタンは不要です。",
                ["simulate_card"] = "カードをシミュレート",
                ["kiosk_information"] = "キオスク情報",
                ["today"] = "今日",
                ["at_a_glance"] = "概要",
                ["reader"] = "リーダー",
                ["central"] = "中央",
                ["queue"] = "キュー",
                ["roster"] = "名簿",
                ["clear"] = "なし",
                ["queue_waiting"] = "{0} 件待機",
                ["needs_refresh"] = "更新が必要",
                ["ready"] = "準備完了",
                ["private_by_default"] = "プライバシーを優先",
                ["private_hint"] = "公開画面では名前を短縮表示します。詳細は管理画面で確認できます。",
                ["sync_roster"] = "名簿を同期",
                ["refresh_status"] = "状態を更新",
                ["roster_sync_requested"] = "名簿の同期を要求しました。",
                ["roster_sync_failed"] = "名簿の同期を開始できませんでした。",
                ["kiosk_status"] = "キオスク状態",
                ["reader_not_connected"] = "リーダー未接続",
                ["storage_unavailable"] = "ローカル保存不可",
                ["reader_update_required"] = "リーダーサービスの更新が必要",
                ["reader_unavailable"] = "リーダーサービス利用不可",
                ["reader_unavailable_message"] = "ローカルのリーダーサービスに接続できません。起動を確認して再試行してください。",
                ["reader_not_connected_message"] = "現在カードを読み取れません。リーダー接続を確認して再試行してください。",
                ["storage_unavailable_message"] = "リーダーサービスがローカルキューへ保存できるまで出勤を確認できません。",
                ["reader_update_message"] = "キオスクとリーダーサービスのプロトコルが一致しません。",
                ["reader_update_hint"] = "管理者にキオスクとリーダーサービスを同時に更新してもらってください。",
                ["try_again"] = "再試行",
                ["operator_entry"] = "オペレーター入力",
                ["find_employee"] = "従業員を検索",
                ["close_manual_entry"] = "手動入力を閉じる",
                ["search_employee_label"] = "名前またはチームで検索",
                ["search_name_team"] = "名前またはチームを検索",
                ["search"] = "検索",
                ["no_matching_employees"] = "一致する従業員がいません。",
                ["employees"] = "従業員",
                ["employee"] = "従業員",
                ["check_in"] = "出勤",
                ["check_out"] = "退勤",
                ["manual_saved_hint"] = "手動入力はリーダーサービスに保存されます。",
                ["one_moment"] = "しばらくお待ちください",
                ["saving_attendance"] = "出勤情報を保存中",
                ["saving_attendance_hint"] = "リーダーがスキャンをローカルに保存しています。",
                ["scan_ready"] = "準備完了",
                ["card_all_you_need"] = "カードをかざすだけ",
                ["scan_ready_hint"] = "一度かざすと、ここに結果が表示されます。",
                ["synchronized"] = "同期済み",
                ["saved_locally"] = "ローカル保存済み",
                ["card_not_recognized_caps"] = "カードを認識できません",
                ["needs_attention"] = "要確認",
                ["not_recorded"] = "未記録",
                ["scan_result"] = "スキャン結果",
                ["card_not_recognized"] = "カードを認識できません",
                ["ask_for_help"] = "担当者にお問い合わせください",
                ["attendance_not_recorded"] = "出勤を記録できませんでした",
                ["scan_complete"] = "スキャン完了",
                ["saved_on_kiosk"] = "このキオスクに保存済み",
                ["not_saved"] = "未保存",
                ["service_unavailable"] = "サービス利用不可",
                ["connected"] = "接続済み",
                ["not_connected"] = "未接続",
                ["unavailable"] = "利用不可",
                ["checking"] = "確認中",
                ["online"] = "オンライン",
                ["offline"] = "オフライン",
                ["page_not_found"] = "ページが見つかりません · Checkpoint",
                ["checkpoint_kiosk"] = "CHECKPOINT キオスク",
                ["page_unavailable"] = "このページは利用できません。",
                ["return_to_checkin"] = "出退勤画面に戻って続行してください。",
                ["back_to_checkin"] = "出退勤に戻る",
                ["status_starting"] = "キオスクを起動しています。",
                ["status_ready"] = "リーダーの準備ができました。カードをかざしてください。",
                ["status_degraded"] = "リーダーは準備完了ですが、中央同期が遅延しています。",
                ["status_pairing"] = "リーダーサービスをペアリングしています。",
                ["status_reader_unavailable"] = "リーダーを利用できません。",
                ["status_storage_unavailable"] = "ローカル保存を利用できません。",
                ["status_upgrade_required"] = "リーダーサービスの更新が必要です。",
                ["status_discovering"] = "リーダーサービスを探しています。",
                ["saved_waiting_network"] = "このキオスクに保存済みです。ネットワークを待機しています。",
                ["attendance_synchronized"] = "出勤情報を同期しました。",
                ["manual_save_failed"] = "リーダーサービスに保存できませんでした。",
                ["scan_save_failed"] = "スキャンをキオスクに保存できませんでした。",
                ["unknown_card_help"] = "このカードを認識できません。担当者にお問い合わせください。",
                ["reader_service_unavailable"] = "リーダーサービスの準備ができていないためスキャンできません。",
                ["test_scan_failed"] = "テストスキャンを記録できませんでした。",
                ["roster_unavailable"] = "このキオスクでは名簿を利用できません。"
            }
        };

    private bool initialized;

    public string LanguageCode { get; private set; } = DefaultLanguage;

    public string this[string key] => Get(key);

    public event Action? Changed;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        try
        {
            var language = await jsRuntime.InvokeAsync<string?>("checkpointKiosk.getLanguage", cancellationToken);
            LanguageCode = Normalize(language);
        }
        catch (JSException)
        {
            LanguageCode = DefaultLanguage;
        }
        catch (InvalidOperationException)
        {
            LanguageCode = DefaultLanguage;
        }
    }

    public async Task SetLanguageAsync(string languageCode, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(languageCode);
        if (normalized.Equals(LanguageCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        LanguageCode = normalized;
        try
        {
            await jsRuntime.InvokeVoidAsync("checkpointKiosk.setLanguage", cancellationToken, LanguageCode);
        }
        catch (JSException)
        {
        }
        catch (InvalidOperationException)
        {
        }

        Changed?.Invoke();
    }

    public string Format(string key, params object?[] arguments)
    {
        var template = Get(key);
        return arguments.Length == 0 ? template : string.Format(System.Globalization.CultureInfo.CurrentCulture, template, arguments);
    }

    private string Get(string key)
    {
        if (Resources.TryGetValue(LanguageCode, out var language)
            && language.TryGetValue(key, out var value))
        {
            return value;
        }

        return Resources[DefaultLanguage].TryGetValue(key, out var fallback) ? fallback : key;
    }

    private static string Normalize(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return DefaultLanguage;
        }

        var value = language.Trim();
        var exact = SupportedLanguages.FirstOrDefault(item => item.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var prefix = value.Split('-', StringSplitOptions.RemoveEmptyEntries)[0];
        return prefix.Equals("zh", StringComparison.OrdinalIgnoreCase)
            ? "zh-TW"
            : prefix.Equals("ja", StringComparison.OrdinalIgnoreCase) ? "ja-JP" : DefaultLanguage;
    }
}
