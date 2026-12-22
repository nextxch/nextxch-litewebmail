(() => {
  'use strict';

  const CSRF_HEADER = { 'X-Requested-With': 'nextxch-litewebmail' };
  const STORAGE_KEY = 'nx_litewebmail_prefs_v1';
  const ACCT_PREFS_PREFIX = 'nx_litewebmail_acct_v1:';
  const TAB_TOKEN_KEY = 'nx_litewebmail_tab_token_v1';
  const ACCOUNTS_STORAGE_KEY = 'nx_litewebmail_accounts_v1';
  const LAST_ACCOUNT_KEY = 'nx_litewebmail_last_acct_v1';
  const RECENT_SEARCH_PREFIX = 'nx_litewebmail_recent_search_v1:';
  const LAYOUT_STORAGE_KEY = 'nx_litewebmail_layout_v1';
  const DEFAULT_SIDEBAR_W = 232;
  const DEFAULT_LIST_W = 380;

  const I18N = {
    de: {
      loginSubtitle: 'Schnelles, leichtgewichtiges IMAP/SMTP-Webmail',
      emailLabel: 'E-Mail-Adresse',
      passwordLabel: 'Passwort',
      customServerSummary: 'Eigenen Mailserver angeben (optional)',
      signInBtn: 'Anmelden',
      signingIn: 'Anmeldung läuft…',
      toggleTheme: 'Design wechseln',
      searchPh: 'E-Mails durchsuchen… (/)',
      searchTitle: 'E-Mails durchsuchen',
      searchModalPh: 'Suchbegriff eingeben…',
      searchScopeLbl: 'Suchbereich',
      recentSearches: 'Letzte Suchen',
      clearRecent: 'Leeren',
      moreActions: 'Weitere Aktionen',
      messageActionsTitle: 'Nachricht',
      searchBtn: 'Suchen',
      clearSearch: 'Suche zurücksetzen',
      searchingIn: 'Suche nach „{q}“ in {folder}…',
      loadingMessages: 'Nachrichten werden geladen…',
      cancelSearch: 'Abbrechen',
      searchScopeHeaders: 'Betreff & Absender',
      searchScopeFull: 'Volltext (inkl. Inhalt)',
      switchToFullText: 'Auch im Text suchen',
      switchToHeaders: 'Nur Betreff/Absender',
      noSearchResults: 'Keine Treffer für „{q}“ in {folder}.',
      searchActiveLabel: 'Suche: „{q}“ ({scope})',
      openAnotherAccount: 'Weiteres Konto in neuem Tab öffnen',
      switchAccountTitle: 'Konto wechseln oder weiteres anmelden',
      accountsTitle: 'Angemeldete Konten',
      addAccount: 'Weiteres Konto anmelden',
      addAccountHint: 'Weiteres E-Mail-Konto hinzufügen',
      backToInbox: 'Zurück',
      signedInAccounts: 'Bereits angemeldete Konten',
      openInNewTab: 'In neuem Tab öffnen',
      logoutAll: 'Alle Konten abmelden',
      logoutAllTitle: 'Alle Konten abmelden?',
      logoutAllMsg: 'Alle {n} angemeldeten Konten werden auf diesem Gerät abgemeldet.',
      switchShort: 'Wechseln',
      activeAccountLbl: 'Aktiv',
      unreadShort: '{n} ungelesen',
      switchedToAccount: 'Konto gewechselt: {email}',
      accountAddedOk: 'Konto hinzugefügt: {email}',
      accountSignedOut: 'Abgemeldet: {email}',
      accountSessionExpired: 'Sitzung für {email} abgelaufen - bitte neu anmelden.',
      pwaInstallTitle: 'Als App installieren (PWA)',
      pwaInstallBtn: 'Installieren',
      pwaInstallReadyHint: 'Installieren Sie nextxch-litewebmail als eigenständige App ohne Browser-Leiste.',
      pwaInstallIosHint: 'iPhone / iPad: In Safari auf „Teilen“ tippen und „Zum Home-Bildschirm“ wählen.',
      pwaInstalledHint: 'Wird bereits als installierte App (PWA) ausgeführt.',
      refresh: 'Aktualisieren',
      settings: 'Einstellungen',
      logout: 'Abmelden',
      compose: 'Neue E-Mail',
      folders: 'Ordner',
      newFolder: 'Neuer Ordner',
      manageFolders: 'Ordner, Abos & Namen verwalten',
      tabGeneral: 'Allgemein',
      tabFolders: 'Ordner, Abos & Namen',
      onlySubscribedLbl: 'Nur abonnierte IMAP-Ordner in der Seitenleiste anzeigen',
      showRealPathsLbl: 'Echte IMAP-Pfade unter Ordnernamen anzeigen',
      specialFoldersTitle: 'Sonderordner-Zuordnung (pro Konto)',
      roleSent: 'Gesendet',
      roleDrafts: 'Entwürfe',
      roleTrash: 'Papierkorb',
      autoDetectOpt: 'Automatisch',
      imapFoldersTableTitle: 'IMAP-Abonnements, echte Server-Pfade & Anzeigenamen',
      colSubscribed: 'Abo',
      colRealPath: 'Echter IMAP-Pfad',
      colDisplayName: 'Anzeigename (Naming)',
      foldersSubSummary: '{sub} von {total} abonniert',
      subscribedOk: 'Ordner „{name}“ abonniert.',
      unsubscribedOk: 'Abonnement für „{name}“ entfernt.',
      resetNameTitle: 'Eigenen Namen zurücksetzen',
      storage: 'Speicher',
      emptyFolder: 'Leeren',
      filterAll: 'Alle',
      filterUnread: 'Ungelesen',
      filterFlagged: 'Markiert',
      markRead: 'Gelesen',
      markUnread: 'Ungelesen',
      delete: 'Löschen',
      prevPage: 'Zurück',
      nextPage: 'Weiter',
      selectMessage: 'Wählen Sie eine E-Mail zum Lesen aus',
      back: 'Zurück',
      reply: 'Antworten',
      replyAll: 'Allen',
      forward: 'Weiterleiten',
      forwardWithAtt: 'Weiterleiten (mit Anhängen)',
      forwardOptions: 'Weiterleitungsoptionen',
      forwardNoAtt: 'Ohne Anhänge',
      forwardNoAttTitle: 'Weiterleiten ohne Anhänge',
      downloadEml: 'Als .eml herunterladen',
      restoreSourceAtts: 'Original-Anhänge ({n})',
      removeAllAtts: 'Alle entfernen',
      origAttTag: 'Original',
      editDraft: 'Entwurf bearbeiten',
      star: 'Markieren',
      unstar: 'Markierung entfernen',
      headers: 'Header',
      print: 'Drucken',
      remoteImagesBlocked: 'Externe Bilder wurden zum Schutz Ihrer Privatsphäre blockiert.',
      loadRemoteImages: 'Bilder laden',
      alwaysLoadSender: 'Immer von diesem Absender',
      alwaysLoadTitle: 'Bilder von diesem Absender immer laden?',
      alwaysLoadMsg: 'Externe Bilder in zukünftigen E-Mails dieses Absenders werden automatisch geladen. Hinweis: Externe Bilder können Tracking-Pixel enthalten, die dem Absender das Öffnen der Nachricht melden.',
      alwaysLoadBtn: 'Immer laden',
      alwaysLoadSavedOk: 'Bilder von {sender} werden künftig automatisch geladen.',
      trustedImageSendersLbl: 'Vertrauenswürdige Absender (Bilder automatisch laden)',
      noTrustedSenders: 'Noch keine Absender freigegeben.',
      trustedSenderRemovedOk: 'Freigabe für {sender} entfernt.',
      to: 'An',
      subject: 'Betreff',
      attachFiles: 'Dateien anhängen',
      send: 'Senden',
      sending: 'Wird gesendet…',
      saveDraft: 'Als Entwurf speichern',
      discard: 'Verwerfen',
      displayName: 'Absendername',
      signature: 'Signatur',
      language: 'Sprache',
      theme: 'Design',
      themeSystem: 'System',
      themeLight: 'Hell',
      themeDark: 'Dunkel',
      pageSizeLbl: 'E-Mails pro Seite',
      sortNewest: '↓ Neueste',
      sortOldest: '↑ Älteste',
      sortOrderTitle: 'Sortierung nach Datum umkehren',
      save: 'Speichern',
      sourceCode: 'Quellcode',
      thirdPartyLicenses: 'Drittanbieter-Lizenzen',
      copy: 'Kopieren',
      close: 'Schließen',
      moveTo: 'Verschieben nach…',
      moveShort: 'Verschieben',
      clearSelection: 'Auswahl aufheben',
      moveOneTitle: 'E-Mail verschieben nach',
      moveManyTitle: '{n} E-Mails verschieben nach',
      filterFoldersPh: 'Ordner filtern…',
      noMatchingFolders: 'Kein passender Ordner gefunden.',
      movedOneOk: 'E-Mail nach „{folder}“ verschoben.',
      movedManyOk: '{n} E-Mails nach „{folder}“ verschoben.',
      dragOneMail: '1 E-Mail verschieben',
      dragManyMails: '{n} E-Mails verschieben',
      noSubject: '(Kein Betreff)',
      noMessages: 'Keine Nachrichten in diesem Ordner.',
      attachmentOnlyHint: 'Diese Nachricht enthält keinen Text. Den Anhang können Sie über die Leiste oben herunterladen.',
      downloadingAtt: 'Anhang wird geladen…',
      allZip: 'Alle als ZIP',
      selectedCount: '{n} ausgewählt',
      sentOk: 'E-Mail gesendet.',
      draftSaved: 'Entwurf gespeichert.',
      settingsSaved: 'Einstellungen gespeichert.',
      copied: 'In Zwischenablage kopiert.',
      newMailArrived: 'Neue E-Mail im Posteingang ({n}).',
      liveConnected: 'Live verbunden (SignalR + IMAP IDLE)',
      liveReconnecting: 'Verbindung wird wiederhergestellt (SignalR)…',
      liveOffline: 'Offline (kein Live-Push)',
      reconnectNow: 'Erneut verbinden',
      reconnectingBtn: 'Verbindet…',
      connBrowserOffline: 'Keine Internetverbindung. Neue E-Mails und Änderungen werden erst nach Wiederverbindung synchronisiert.',
      connLostOffline: 'Verbindung zum Mailserver verloren. Neue E-Mails und Änderungen werden erst nach Wiederverbindung synchronisiert.',
      connReconnecting: 'Verbindung zum Mailserver unterbrochen - Wiederverbindung läuft…',
      connRestored: 'Verbindung wiederhergestellt.',
      connStillOffline: 'Weiterhin keine Verbindung.',
      connNetworkErr: 'Keine Verbindung zum Server.',
      connModalWaitingTitle: 'Warte auf Verbindung…',
      connModalOfflineTitle: 'Verbindung unterbrochen',
      connModalExpiredTitle: 'Sitzung abgelaufen',
      connModalWaitingMsg: 'Die Verbindung zum Mailserver wurde unterbrochen. Es wird automatisch versucht, die Verbindung wiederherzustellen.',
      connModalBrowserOfflineMsg: 'Ihr Gerät hat derzeit keine Internetverbindung. Sobald das Netz wieder da ist, wird automatisch verbunden.',
      connModalExpiredMsg: 'Ihre Sitzung am Mailserver ist abgelaufen oder wurde nach einem Server-Neustart beendet. Bitte melden Sie sich erneut an.',
      connModalAttemptMeta: 'Automatischer Verbindungsversuch läuft… (Versuch {n})',
      connModalWaitingNetMeta: 'Warte auf Netzwerkverbindung…',
      connModalExpiredMeta: 'Anmeldung erforderlich',
      connModalRefresh: 'Seite neu laden',
      connModalGotoLogin: 'Zum Login',
      connModalBackToDraft: 'Zurück zum offenen Entwurf',
      draftUnsaved: 'Ungespeicherte Änderungen',
      draftAutosaving: 'Entwurf wird gespeichert…',
      draftAutoSavedAt: 'Entwurf gespeichert ({time})',
      draftOfflinePending: 'Offline - Entwurf wartet auf Verbindung',
      draftAutosaveFailed: 'Entwurf konnte nicht gespeichert werden',
      draftDiscarded: 'Entwurf verworfen.',
      promptFolderName: 'Name für den neuen Ordner:',
      promptRenameFolder: 'Neuer Name für Ordner "{name}":',
      cancel: 'Abbrechen',
      createBtn: 'Erstellen',
      renameBtn: 'Umbenennen',
      newFolderTitle: 'Neuen Ordner erstellen',
      renameFolderTitle: 'Ordner umbenennen',
      permDeleteOneTitle: 'E-Mail endgültig löschen?',
      permDeleteManyTitle: '{n} E-Mails endgültig löschen?',
      permDeleteOneMsg: 'Diese Nachricht wird dauerhaft vom Mailserver entfernt.',
      permDeleteManyMsg: '{n} ausgewählte Nachrichten werden dauerhaft vom Mailserver entfernt.',
      permDeleteBtn: 'Endgültig löschen',
      cannotUndoHint: 'Dieser Vorgang kann nicht rückgängig gemacht werden.',
      deleteFolderTitle: 'Ordner löschen?',
      confirmDeleteFolder: 'Möchten Sie den Ordner „{name}“ einschließlich aller enthaltenen Nachrichten löschen?',
      deleteFolderBtn: 'Ordner löschen',
      emptyFolderTitle: 'Ordner leeren?',
      confirmEmptyFolder: 'Alle {n} Nachrichten in „{name}“ werden dauerhaft gelöscht.',
      emptyFolderBtn: 'Ordner leeren',
      deletedOneOk: 'E-Mail endgültig gelöscht.',
      deletedManyOk: '{n} E-Mails endgültig gelöscht.',
      movedToTrashOneOk: 'In den Papierkorb verschoben.',
      movedToTrashManyOk: '{n} E-Mails in den Papierkorb verschoben.',
      folderEmptiedOk: 'Ordner „{name}“ wurde geleert.',
      folderDeletedOk: 'Ordner „{name}“ wurde gelöscht.',
      folderRoles: {
        inbox: 'Posteingang',
        drafts: 'Entwürfe',
        sent: 'Gesendet',
        junk: 'Spam',
        trash: 'Papierkorb',
        archive: 'Archiv'
      }
    },
    en: {
      loginSubtitle: 'Fast, lightweight IMAP/SMTP webmail',
      emailLabel: 'Email address',
      passwordLabel: 'Password',
      customServerSummary: 'Specify custom mail server (optional)',
      signInBtn: 'Sign in',
      signingIn: 'Signing in…',
      toggleTheme: 'Switch theme',
      searchPh: 'Search messages… (/)',
      searchTitle: 'Search messages',
      searchModalPh: 'Enter search term…',
      searchScopeLbl: 'Search scope',
      recentSearches: 'Recent searches',
      clearRecent: 'Clear',
      moreActions: 'More actions',
      messageActionsTitle: 'Message',
      searchBtn: 'Search',
      clearSearch: 'Clear search',
      searchingIn: 'Searching for "{q}" in {folder}…',
      loadingMessages: 'Loading messages…',
      cancelSearch: 'Cancel',
      searchScopeHeaders: 'Subject & Sender',
      searchScopeFull: 'Full text (incl. body)',
      switchToFullText: 'Search full text',
      switchToHeaders: 'Headers only',
      noSearchResults: 'No matches for "{q}" in {folder}.',
      searchActiveLabel: 'Search: "{q}" ({scope})',
      openAnotherAccount: 'Open another account in a new tab',
      switchAccountTitle: 'Switch account or add another',
      accountsTitle: 'Signed-in accounts',
      addAccount: 'Add another account',
      addAccountHint: 'Add another email account',
      backToInbox: 'Back',
      signedInAccounts: 'Already signed-in accounts',
      openInNewTab: 'Open in new tab',
      logoutAll: 'Sign out all accounts',
      logoutAllTitle: 'Sign out of all accounts?',
      logoutAllMsg: 'All {n} signed-in accounts will be signed out on this device.',
      switchShort: 'Switch',
      activeAccountLbl: 'Active',
      unreadShort: '{n} unread',
      switchedToAccount: 'Switched account: {email}',
      accountAddedOk: 'Account added: {email}',
      accountSignedOut: 'Signed out: {email}',
      accountSessionExpired: 'Session for {email} expired - please sign in again.',
      pwaInstallTitle: 'Install as App (PWA)',
      pwaInstallBtn: 'Install',
      pwaInstallReadyHint: 'Install nextxch-litewebmail as a standalone app without browser chrome.',
      pwaInstallIosHint: 'iPhone / iPad: Tap Share in Safari and choose "Add to Home Screen".',
      pwaInstalledHint: 'Already running as an installed app (PWA).',
      refresh: 'Refresh',
      settings: 'Settings',
      logout: 'Sign out',
      compose: 'New message',
      folders: 'Folders',
      newFolder: 'New folder',
      manageFolders: 'Manage folders, subscriptions & names',
      tabGeneral: 'General',
      tabFolders: 'Folders, Subscriptions & Names',
      onlySubscribedLbl: 'Only show subscribed IMAP folders in sidebar',
      showRealPathsLbl: 'Show real IMAP paths below folder names',
      specialFoldersTitle: 'Special folder mapping (per account)',
      roleSent: 'Sent',
      roleDrafts: 'Drafts',
      roleTrash: 'Trash',
      autoDetectOpt: 'Automatic',
      imapFoldersTableTitle: 'IMAP Subscriptions, Real Server Paths & Display Names',
      colSubscribed: 'Sub',
      colRealPath: 'Real IMAP Path',
      colDisplayName: 'Display Name (Naming)',
      foldersSubSummary: '{sub} of {total} subscribed',
      subscribedOk: 'Subscribed to "{name}".',
      unsubscribedOk: 'Unsubscribed from "{name}".',
      resetNameTitle: 'Reset custom name',
      storage: 'Storage',
      emptyFolder: 'Empty',
      filterAll: 'All',
      filterUnread: 'Unread',
      filterFlagged: 'Starred',
      markRead: 'Mark read',
      markUnread: 'Mark unread',
      delete: 'Delete',
      prevPage: 'Previous',
      nextPage: 'Next',
      selectMessage: 'Select a message to read',
      back: 'Back',
      reply: 'Reply',
      replyAll: 'Reply all',
      forward: 'Forward',
      forwardWithAtt: 'Forward (with attachments)',
      forwardOptions: 'Forward options',
      forwardNoAtt: 'Without attachments',
      forwardNoAttTitle: 'Forward without attachments',
      downloadEml: 'Download as .eml',
      restoreSourceAtts: 'Original attachments ({n})',
      removeAllAtts: 'Remove all',
      origAttTag: 'Original',
      editDraft: 'Edit draft',
      star: 'Star',
      unstar: 'Unstar',
      headers: 'Headers',
      print: 'Print',
      remoteImagesBlocked: 'Remote images were blocked to protect your privacy.',
      loadRemoteImages: 'Load images',
      alwaysLoadSender: 'Always from this sender',
      alwaysLoadTitle: 'Always load remote images from this sender?',
      alwaysLoadMsg: 'Remote images in future emails from this sender will load automatically. Note: Remote images may contain tracking pixels that notify the sender when you open the message.',
      alwaysLoadBtn: 'Always load',
      alwaysLoadSavedOk: 'Images from {sender} will now load automatically.',
      trustedImageSendersLbl: 'Trusted image senders (auto-load remote images)',
      noTrustedSenders: 'No trusted senders yet.',
      trustedSenderRemovedOk: 'Removed {sender} from trusted image senders.',
      to: 'To',
      subject: 'Subject',
      attachFiles: 'Attach files',
      send: 'Send',
      sending: 'Sending…',
      saveDraft: 'Save draft',
      discard: 'Discard',
      displayName: 'Display name',
      signature: 'Signature',
      language: 'Language',
      theme: 'Theme',
      themeSystem: 'System',
      themeLight: 'Light',
      themeDark: 'Dark',
      pageSizeLbl: 'Emails per page',
      sortNewest: '↓ Newest',
      sortOldest: '↑ Oldest',
      sortOrderTitle: 'Toggle date sort order',
      save: 'Save',
      sourceCode: 'Source Code',
      thirdPartyLicenses: 'Third-Party Licenses',
      copy: 'Copy',
      close: 'Close',
      moveTo: 'Move to…',
      moveShort: 'Move',
      clearSelection: 'Clear selection',
      moveOneTitle: 'Move message to',
      moveManyTitle: 'Move {n} messages to',
      filterFoldersPh: 'Filter folders…',
      noMatchingFolders: 'No matching folders found.',
      movedOneOk: 'Moved message to "{folder}".',
      movedManyOk: 'Moved {n} messages to "{folder}".',
      dragOneMail: 'Move 1 message',
      dragManyMails: 'Move {n} messages',
      noSubject: '(No subject)',
      noMessages: 'No messages in this folder.',
      attachmentOnlyHint: 'This message contains no text. You can download the attachment from the bar above.',
      downloadingAtt: 'Downloading attachment…',
      allZip: 'Download all (.zip)',
      selectedCount: '{n} selected',
      sentOk: 'Message sent.',
      draftSaved: 'Draft saved.',
      settingsSaved: 'Settings saved.',
      copied: 'Copied to clipboard.',
      newMailArrived: 'New email in Inbox ({n}).',
      liveConnected: 'Live connected (SignalR + IMAP IDLE)',
      liveReconnecting: 'Reconnecting live updates (SignalR)…',
      liveOffline: 'Offline (live push paused)',
      reconnectNow: 'Reconnect',
      reconnectingBtn: 'Reconnecting…',
      connBrowserOffline: 'No internet connection. New mail and changes will sync once you are back online.',
      connLostOffline: 'Connection to the mail server lost. New mail and changes will sync once reconnected.',
      connReconnecting: 'Connection to the mail server interrupted - reconnecting…',
      connRestored: 'Connection restored.',
      connStillOffline: 'Still offline.',
      connNetworkErr: 'Unable to reach server.',
      connModalWaitingTitle: 'Waiting for connection…',
      connModalOfflineTitle: 'Connection lost',
      connModalExpiredTitle: 'Session expired',
      connModalWaitingMsg: 'The connection to the mail server was interrupted. Reconnecting automatically in the background.',
      connModalBrowserOfflineMsg: 'Your device is currently offline. Reconnection will resume automatically once network access returns.',
      connModalExpiredMsg: 'Your mail server session has expired or ended after a server restart. Please sign in again.',
      connModalAttemptMeta: 'Reconnecting automatically… (attempt {n})',
      connModalWaitingNetMeta: 'Waiting for network connection…',
      connModalExpiredMeta: 'Sign-in required',
      connModalRefresh: 'Reload page',
      connModalGotoLogin: 'Go to Login',
      connModalBackToDraft: 'Back to open draft',
      draftUnsaved: 'Unsaved changes',
      draftAutosaving: 'Saving draft…',
      draftAutoSavedAt: 'Draft saved ({time})',
      draftOfflinePending: 'Offline - draft waiting for connection',
      draftAutosaveFailed: 'Failed to save draft',
      draftDiscarded: 'Draft discarded.',
      promptFolderName: 'New folder name:',
      promptRenameFolder: 'New name for folder "{name}":',
      cancel: 'Cancel',
      createBtn: 'Create',
      renameBtn: 'Rename',
      newFolderTitle: 'Create new folder',
      renameFolderTitle: 'Rename folder',
      permDeleteOneTitle: 'Permanently delete message?',
      permDeleteManyTitle: 'Permanently delete {n} messages?',
      permDeleteOneMsg: 'This message will be permanently removed from the mail server.',
      permDeleteManyMsg: '{n} selected messages will be permanently removed from the mail server.',
      permDeleteBtn: 'Delete permanently',
      cannotUndoHint: 'This action cannot be undone.',
      deleteFolderTitle: 'Delete folder?',
      confirmDeleteFolder: 'Permanently delete folder "{name}" and all messages inside it?',
      deleteFolderBtn: 'Delete folder',
      emptyFolderTitle: 'Empty folder?',
      confirmEmptyFolder: 'All {n} messages in "{name}" will be permanently deleted.',
      emptyFolderBtn: 'Empty folder',
      deletedOneOk: 'Message permanently deleted.',
      deletedManyOk: '{n} messages permanently deleted.',
      movedToTrashOneOk: 'Moved to Trash.',
      movedToTrashManyOk: '{n} messages moved to Trash.',
      folderEmptiedOk: 'Folder "{name}" emptied.',
      folderDeletedOk: 'Folder "{name}" deleted.',
      folderRoles: {
        inbox: 'Inbox',
        drafts: 'Drafts',
        sent: 'Sent',
        junk: 'Spam',
        trash: 'Trash',
        archive: 'Archive'
      }
    }
  };

  const ALLOWED_PAGE_SIZES = [25, 50, 100, 200];

  function normalizePageSize(val) {
    const n = parseInt(val, 10);
    return ALLOWED_PAGE_SIZES.includes(n) ? n : 50;
  }

  const initialPrefs = loadPrefs();
  const state = {
    config: null,
    token: loadTabToken(),
    accounts: [],
    addingAccount: false,
    deferredInstallPrompt: null,
    keepaliveTimer: null,
    session: null,
    hub: null,
    hubRefreshTimer: null,
    liveState: 'connecting',
    wasDisconnected: false,
    reconnectTimer: null,
    reconnectAttempts: 0,
    reconnectingNow: false,
    connModalDelayTimer: null,
    connModalVisible: false,
    connModalDismissedForCompose: false,
    expiredSessionEmail: '',
    folders: [],
    currentFolder: 'INBOX',
    page: 1,
    pageSize: normalizePageSize(initialPrefs.pageSize),
    sortOrder: initialPrefs.sortOrder === 'asc' ? 'asc' : 'desc',
    totalCount: 0,
    query: '',
    searchScope: 'headers',
    filter: 'all',
    messages: [],
    messagesAbort: null,
    messagesReqSeq: 0,
    detailAbort: null,
    detailReqSeq: 0,
    detailCache: new Map(),
    selectedUids: new Set(),
    selectionAnchorUid: null,
    focusedUid: null,
    shiftBaseSelectedUids: null,
    kbdOpenTimer: null,
    moveTargetUids: [],
    moveFolderActiveIdx: 0,
    draggingUids: [],
    ctxMenuUids: [],
    bulkBusy: false,
    activeMessage: null,
    composeFiles: [],
    composeSourceAtts: [],
    composeAllSourceAtts: [],
    composeCtx: { inReplyTo: '', replyFolder: '', replyUid: null, draftUid: null, draftFolder: '', sourceFolder: '', sourceUid: null },
    composeAutosaveTimer: null,
    composeSavedSnapshot: '',
    composeBusy: false,
    composeAutosavePromise: null,
    composePendingAutosave: false,
    prefs: initialPrefs,
    acctPrefs: {
      displayName: '',
      signature: '',
      onlySubscribed: null,
      showRealPaths: false,
      folderNames: {},
      specialFolders: { sent: '', drafts: '', trash: '' },
      trustedImageSenders: []
    }
  };

  const $ = (id) => document.getElementById(id);

  function loadTabToken() {
    try { return sessionStorage.getItem(TAB_TOKEN_KEY) || ''; } catch { return ''; }
  }

  function saveTabToken(token) {
    state.token = token || '';
    try {
      if (state.token) sessionStorage.setItem(TAB_TOKEN_KEY, state.token);
      else sessionStorage.removeItem(TAB_TOKEN_KEY);
    } catch {}
  }

  function loadAccounts() {
    // Purge any legacy token entries from localStorage so active Bearer tokens live strictly in sessionStorage
    try { localStorage.removeItem(ACCOUNTS_STORAGE_KEY); } catch {}
    try { localStorage.removeItem(LAST_ACCOUNT_KEY); } catch {}
    try {
      const raw = JSON.parse(sessionStorage.getItem(ACCOUNTS_STORAGE_KEY) || '[]');
      if (!Array.isArray(raw)) return [];
      const seen = new Set();
      const cleaned = [];
      for (const item of raw) {
        const email = String(item?.email || '').trim();
        const token = String(item?.token || '').trim();
        if (!email || !token) continue;
        const key = email.toLowerCase();
        if (seen.has(key)) continue;
        seen.add(key);
        cleaned.push({
          email,
          token,
          unreadCount: typeof item.unreadCount === 'number' ? item.unreadCount : null,
          lastFolder: typeof item.lastFolder === 'string' && item.lastFolder ? item.lastFolder : 'INBOX'
        });
      }
      return cleaned;
    } catch {
      return [];
    }
  }

  function saveAccounts() {
    try {
      if (state.accounts.length > 0) {
        sessionStorage.setItem(ACCOUNTS_STORAGE_KEY, JSON.stringify(state.accounts));
      } else {
        sessionStorage.removeItem(ACCOUNTS_STORAGE_KEY);
      }
    } catch {}
  }

  function setLastAccountEmail(email) {
    try {
      if (email) sessionStorage.setItem(LAST_ACCOUNT_KEY, String(email).trim().toLowerCase());
      else sessionStorage.removeItem(LAST_ACCOUNT_KEY);
    } catch {}
  }

  function getLastAccountEmail() {
    try { return (sessionStorage.getItem(LAST_ACCOUNT_KEY) || '').trim().toLowerCase(); } catch { return ''; }
  }

  function upsertAccount(email, token, extras = {}) {
    const cleanEmail = String(email || '').trim();
    const cleanToken = String(token || '').trim();
    if (!cleanEmail || !cleanToken) return null;
    const key = cleanEmail.toLowerCase();
    const idx = state.accounts.findIndex((a) => a.email.toLowerCase() === key);
    let oldToken = null;
    if (idx >= 0) {
      if (state.accounts[idx].token !== cleanToken) oldToken = state.accounts[idx].token;
      state.accounts[idx] = {
        ...state.accounts[idx],
        email: cleanEmail,
        token: cleanToken,
        ...extras
      };
    } else {
      state.accounts.push({
        email: cleanEmail,
        token: cleanToken,
        unreadCount: typeof extras.unreadCount === 'number' ? extras.unreadCount : null,
        lastFolder: extras.lastFolder || 'INBOX'
      });
    }
    saveAccounts();
    setLastAccountEmail(cleanEmail);
    renderAccountSwitcher();
    return oldToken;
  }

  function removeAccountByToken(token) {
    if (!token) return;
    const before = state.accounts.length;
    state.accounts = state.accounts.filter((a) => a.token !== token);
    if (state.accounts.length !== before) {
      saveAccounts();
      if (state.accounts.length === 0) setLastAccountEmail('');
      renderAccountSwitcher();
    }
  }

  function updateAccountMeta(token, patch) {
    const acct = state.accounts.find((a) => a.token === token);
    if (!acct) return;
    let changed = false;
    for (const [k, v] of Object.entries(patch)) {
      if (acct[k] !== v) {
        acct[k] = v;
        changed = true;
      }
    }
    if (changed) saveAccounts();
  }

  function accountInitials(email) {
    const local = String(email || '?').split('@')[0] || '?';
    const parts = local.split(/[._-]+/).filter(Boolean);
    if (parts.length >= 2) return (parts[0][0] + parts[1][0]).toUpperCase();
    return local.slice(0, 2).toUpperCase();
  }

  function isStandalonePwa() {
    try {
      return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
    } catch {
      return false;
    }
  }

  function isIosDevice() {
    return /iPad|iPhone|iPod/.test(navigator.userAgent || '')
      || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
  }

  function closeAccountMenu() {
    const menu = $('accountMenu');
    const btn = $('btnAccountSwitcher');
    const bd = $('accountBackdrop');
    if (menu) menu.classList.add('hidden');
    if (bd) bd.classList.add('hidden');
    if (btn) btn.setAttribute('aria-expanded', 'false');
  }

  function openAccountMenu() {
    renderAccountSwitcher();
    const menu = $('accountMenu');
    const btn = $('btnAccountSwitcher');
    const bd = $('accountBackdrop');
    if (menu) menu.classList.remove('hidden');
    if (bd && window.innerWidth <= 768) bd.classList.remove('hidden');
    if (btn) btn.setAttribute('aria-expanded', 'true');
  }

  function recentSearchKey() {
    return RECENT_SEARCH_PREFIX + String(state.session?.email || 'default').toLowerCase();
  }

  function loadRecentSearches() {
    try {
      const arr = JSON.parse(localStorage.getItem(recentSearchKey()) || '[]');
      return Array.isArray(arr) ? arr.filter((x) => typeof x === 'string' && x.trim()).slice(0, 6) : [];
    } catch {
      return [];
    }
  }

  function recordRecentSearch(term) {
    const clean = String(term || '').trim();
    if (!clean) return;
    const prev = loadRecentSearches().filter((x) => x.toLowerCase() !== clean.toLowerCase());
    prev.unshift(clean);
    try { localStorage.setItem(recentSearchKey(), JSON.stringify(prev.slice(0, 6))); } catch {}
  }

  function clearRecentSearches() {
    try { localStorage.removeItem(recentSearchKey()); } catch {}
    renderRecentSearches();
  }

  function renderRecentSearches() {
    const box = $('recentSearchesBox');
    const list = $('recentSearchesList');
    if (!box || !list) return;
    const items = loadRecentSearches();
    if (items.length === 0) {
      box.classList.add('hidden');
      list.innerHTML = '';
      return;
    }
    box.classList.remove('hidden');
    const frag = document.createDocumentFragment();
    for (const term of items) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'recent-chip';
      btn.textContent = term;
      btn.addEventListener('click', () => {
        $('mobileSearchInput').value = term;
        $('btnClearMobileSearchInput').classList.remove('hidden');
        submitMobileSearch();
      });
      frag.appendChild(btn);
    }
    list.replaceChildren(frag);
  }

  let modalSearchScope = 'headers';

  function setModalSearchScope(scope) {
    modalSearchScope = scope === 'full' ? 'full' : 'headers';
    $('btnScopeHeaders')?.classList.toggle('active', modalSearchScope === 'headers');
    $('btnScopeFull')?.classList.toggle('active', modalSearchScope === 'full');
  }

  function openSearchModal() {
    closeAccountMenu();
    closeMobileSidebar();
    const inp = $('mobileSearchInput');
    inp.value = state.query || '';
    $('btnClearMobileSearchInput').classList.toggle('hidden', !inp.value.trim());
    $('btnResetMobileSearch').classList.toggle('hidden', !state.query);
    setModalSearchScope(state.searchScope || 'headers');
    renderRecentSearches();
    $('searchModal').classList.remove('hidden');
    setTimeout(() => {
      inp.focus();
      try { inp.setSelectionRange(inp.value.length, inp.value.length); } catch {}
    }, 30);
  }

  function closeSearchModal() {
    $('searchModal')?.classList.add('hidden');
  }

  function submitMobileSearch() {
    const val = ($('mobileSearchInput').value || '').trim();
    closeSearchModal();
    if (!val) {
      clearSearch();
      return;
    }
    recordRecentSearch(val);
    state.query = val;
    state.searchScope = modalSearchScope;
    state.page = 1;
    $('searchInput').value = val;
    $('btnClearSearch').classList.toggle('hidden', false);
    document.querySelector('.workspace')?.classList.remove('reading');
    loadMessages();
  }

  function closeReaderPopovers() {
    for (const [menuId, btnId] of [
      ['forwardMenu', 'btnForwardMenu'],
      ['readerMoveMenu', 'btnReaderMove'],
      ['readerMoreMenu', 'btnReaderMore']
    ]) {
      const m = $(menuId);
      const b = $(btnId);
      if (m) m.classList.add('hidden');
      if (b) b.setAttribute('aria-expanded', 'false');
    }
  }

  function toggleReaderPopover(menuId, btnId) {
    const m = $(menuId);
    const b = $(btnId);
    if (!m || !b) return;
    const willOpen = m.classList.contains('hidden');
    closeReaderPopovers();
    closeAccountMenu();
    if (willOpen) {
      m.classList.remove('hidden');
      b.setAttribute('aria-expanded', 'true');
    }
  }

  function closeReaderActionsSheet() {
    $('readerActionsModal')?.classList.add('hidden');
  }

  function openReaderActionsSheet() {
    if (!state.activeMessage) return;
    closeAccountMenu();
    const d = state.activeMessage;
    const attCount = (d.attachments && d.attachments.length) || 0;
    $('sheetForwardLbl').textContent = attCount > 0 ? `${t('forward')} (${attCount})` : t('forward');
    $('sheetBtnForwardNoAtt').classList.toggle('hidden', attCount === 0);
    $('sheetStarLbl').textContent = d.isFlagged ? t('unstar') : t('star');
    $('readerActionsMain').classList.remove('hidden');
    $('readerActionsModal').classList.remove('hidden');
  }

  function closeMsgContextMenu() {
    $('msgContextMenu')?.classList.add('hidden');
    state.ctxMenuUids = [];
  }

  function openMsgContextMenu(ev, uids) {
    if (!uids || uids.length === 0) return;
    ev.preventDefault();
    closeReaderPopovers();
    closeAccountMenu();
    const menu = $('msgContextMenu');
    if (!menu) return;
    state.ctxMenuUids = uids.slice();
    const n = uids.length;

    const head = $('ctxMenuHead');
    if (head) {
      head.textContent = t('selectedCount', { n });
      head.classList.toggle('hidden', n < 2);
    }
    const moveLbl = $('ctxMoveLbl');
    if (moveLbl) moveLbl.textContent = n > 1 ? `${t('moveTo')} (${n})` : t('moveTo');
    const delLbl = $('ctxDeleteLbl');
    if (delLbl) delLbl.textContent = n > 1 ? `${t('delete')} (${n})` : t('delete');

    const visibleTargets = state.messages.filter((m) => uids.includes(m.uid));
    const allFlagged = visibleTargets.length > 0 && visibleTargets.every((m) => m.isFlagged);
    const starLbl = $('ctxStarLbl');
    if (starLbl) starLbl.textContent = allFlagged ? t('unstar') : t('star');

    menu.classList.remove('hidden');
    const mw = menu.offsetWidth || 220;
    const mh = menu.offsetHeight || 220;
    const x = Math.min(ev.clientX, Math.max(8, window.innerWidth - mw - 8));
    const y = Math.min(ev.clientY, Math.max(8, window.innerHeight - mh - 8));
    menu.style.left = `${x}px`;
    menu.style.top = `${y}px`;
  }

  function closeMoveFolderModal() {
    $('moveFolderModal')?.classList.add('hidden');
    state.moveTargetUids = [];
  }

  function getFilteredMoveFolders(queryText) {
    const q = String(queryText || '').trim().toLowerCase();
    return getSidebarFolders().filter((f) => {
      if (!f.canSelect || f.fullName === state.currentFolder) return false;
      if (!q) return true;
      return folderDisplayName(f).toLowerCase().includes(q) || f.fullName.toLowerCase().includes(q);
    });
  }

  function renderMoveFolderModalList() {
    const list = $('moveFolderList');
    const filterEl = $('moveFolderFilter');
    if (!list) return;
    const q = filterEl ? filterEl.value : '';
    const folders = getFilteredMoveFolders(q);
    const showPaths = !!state.acctPrefs?.showRealPaths || Boolean(q.trim());

    if (folders.length === 0) {
      list.innerHTML = '';
      const empty = document.createElement('div');
      empty.className = 'move-folder-empty';
      empty.textContent = t('noMatchingFolders');
      list.appendChild(empty);
      state.moveFolderActiveIdx = -1;
      return;
    }

    if (state.moveFolderActiveIdx < 0 || state.moveFolderActiveIdx >= folders.length) {
      state.moveFolderActiveIdx = 0;
    }

    const frag = document.createDocumentFragment();
    folders.forEach((f, idx) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'move-folder-item' + (idx === state.moveFolderActiveIdx ? ' active' : '');
      btn.setAttribute('role', 'option');
      btn.dataset.fullName = f.fullName;
      btn.style.paddingLeft = `${10 + (q.trim() ? 0 : f.depth * 14)}px`;

      btn.innerHTML = `${folderIconSvg(f.role)}<span class="move-folder-label"><span class="move-folder-name"></span></span>`;
      const disp = folderDisplayName(f);
      btn.querySelector('.move-folder-name').textContent = disp;
      if (showPaths && disp.toLowerCase() !== f.fullName.toLowerCase()) {
        const pathEl = document.createElement('span');
        pathEl.className = 'move-folder-path';
        pathEl.textContent = f.fullName;
        btn.querySelector('.move-folder-label').appendChild(pathEl);
      }

      btn.addEventListener('click', () => {
        const uids = state.moveTargetUids.slice();
        closeMoveFolderModal();
        if (uids.length > 0) moveMessages(uids, f.fullName);
      });
      frag.appendChild(btn);
    });
    list.replaceChildren(frag);
  }

  function openMoveFolderModal(uids) {
    if (!uids || uids.length === 0) return;
    closeReaderPopovers();
    closeAccountMenu();
    closeReaderActionsSheet();
    state.moveTargetUids = uids.slice();
    state.moveFolderActiveIdx = 0;
    $('moveFolderTitle').textContent = uids.length === 1
      ? t('moveOneTitle')
      : t('moveManyTitle', { n: uids.length });
    const filterEl = $('moveFolderFilter');
    if (filterEl) filterEl.value = '';
    renderMoveFolderModalList();
    $('moveFolderModal').classList.remove('hidden');
    if (filterEl && window.innerWidth > 768) {
      setTimeout(() => filterEl.focus(), 20);
    }
  }

  function renderAccountSwitcher() {
    const email = state.session?.email || '';
    const initials = accountInitials(email);
    const pillAvatar = $('accountPillAvatar');
    const pillEmail = $('userEmailLabel');
    const countBadge = $('accountCountBadge');
    const sbAvatar = $('sidebarAccountAvatar');
    const sbEmail = $('sidebarAccountEmail');

    if (pillAvatar) pillAvatar.textContent = initials;
    if (pillEmail) pillEmail.textContent = email;
    if (sbAvatar) sbAvatar.textContent = initials;
    if (sbEmail) sbEmail.textContent = email;

    const total = state.accounts.length;
    if (countBadge) {
      countBadge.textContent = String(total);
      countBadge.classList.toggle('hidden', total < 2);
    }

    const menuCount = $('accountMenuCount');
    if (menuCount) menuCount.textContent = String(total);

    const newTabBtn = $('btnNewTabAccount');
    if (newTabBtn) newTabBtn.classList.toggle('hidden', isStandalonePwa());

    const logoutAllBtn = $('btnLogoutAll');
    if (logoutAllBtn) logoutAllBtn.classList.toggle('hidden', total < 2);

    const listEl = $('accountMenuList');
    if (listEl) {
      const frag = document.createDocumentFragment();
      for (const acct of state.accounts) {
        const isActive = acct.token === state.token;
        const row = document.createElement('div');
        row.className = 'account-row' + (isActive ? ' active' : '');
        row.setAttribute('role', 'menuitem');

        const av = document.createElement('span');
        av.className = 'acct-avatar-xs';
        av.textContent = accountInitials(acct.email);

        const main = document.createElement('div');
        main.className = 'account-row-main';
        const em = document.createElement('span');
        em.className = 'account-row-email';
        em.textContent = acct.email;
        main.appendChild(em);

        if (isActive || (typeof acct.unreadCount === 'number' && acct.unreadCount > 0)) {
          const meta = document.createElement('span');
          meta.className = 'account-row-meta';
          const bits = [];
          if (isActive) bits.push(t('activeAccountLbl'));
          if (typeof acct.unreadCount === 'number' && acct.unreadCount > 0) {
            bits.push(t('unreadShort', { n: acct.unreadCount > 999 ? '999+' : acct.unreadCount }));
          }
          meta.textContent = bits.join(' · ');
          main.appendChild(meta);
        }

        row.append(av, main);

        if (isActive) {
          const mark = document.createElement('span');
          mark.className = 'account-row-active-mark';
          mark.setAttribute('aria-hidden', 'true');
          mark.innerHTML = '<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"/></svg>';
          row.appendChild(mark);
        }

        const outBtn = document.createElement('button');
        outBtn.type = 'button';
        outBtn.className = 'account-row-out';
        outBtn.title = `${t('logout')} (${acct.email})`;
        outBtn.innerHTML = '&times;';
        outBtn.addEventListener('click', (ev) => {
          ev.stopPropagation();
          logoutAccount(acct);
        });
        row.appendChild(outBtn);

        row.addEventListener('click', () => {
          closeAccountMenu();
          if (!isActive) switchToAccount(acct);
        });
        frag.appendChild(row);
      }
      listEl.replaceChildren(frag);
    }

    renderLoginSavedAccounts();
  }

  function renderLoginSavedAccounts() {
    const box = $('loginSavedAccounts');
    const list = $('loginSavedAccountsList');
    if (!box || !list) return;
    if (state.accounts.length === 0) {
      box.classList.add('hidden');
      list.innerHTML = '';
      return;
    }
    box.classList.remove('hidden');
    const frag = document.createDocumentFragment();
    for (const acct of state.accounts) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'login-saved-btn';
      const av = document.createElement('span');
      av.className = 'acct-avatar-xs';
      av.textContent = accountInitials(acct.email);
      const em = document.createElement('span');
      em.className = 'login-saved-email';
      em.textContent = acct.email;
      btn.append(av, em);
      btn.addEventListener('click', () => {
        state.addingAccount = false;
        switchToAccount(acct);
      });
      frag.appendChild(btn);
    }
    list.replaceChildren(frag);
  }

  function updatePwaInstallUi() {
    const box = $('pwaInstallBox');
    const hint = $('pwaInstallHint');
    const btn = $('btnInstallPwa');
    if (!box || !hint || !btn) return;
    if (isStandalonePwa()) {
      hint.textContent = t('pwaInstalledHint');
      btn.classList.add('hidden');
      box.classList.remove('hidden');
    } else if (state.deferredInstallPrompt) {
      hint.textContent = t('pwaInstallReadyHint');
      btn.classList.remove('hidden');
      box.classList.remove('hidden');
    } else if (isIosDevice()) {
      hint.textContent = t('pwaInstallIosHint');
      btn.classList.add('hidden');
      box.classList.remove('hidden');
    } else {
      box.classList.add('hidden');
    }
  }

  function loadPrefs() {
    try {
      const parsed = JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}');
      return {
        lang: parsed.lang || '',
        theme: parsed.theme || 'system',
        pageSize: normalizePageSize(parsed.pageSize),
        sortOrder: parsed.sortOrder === 'asc' ? 'asc' : 'desc',
        displayName: parsed.displayName || '',
        signature: parsed.signature || ''
      };
    } catch {
      return { lang: '', theme: 'system', pageSize: 50, sortOrder: 'desc', displayName: '', signature: '' };
    }
  }

  function savePrefs() {
    try { localStorage.setItem(STORAGE_KEY, JSON.stringify(state.prefs)); } catch {}
  }

  function loadAccountPrefs(email) {
    const key = ACCT_PREFS_PREFIX + String(email || '').toLowerCase();
    try {
      const parsed = JSON.parse(localStorage.getItem(key) || 'null');
      if (parsed) {
        return {
          displayName: parsed.displayName || '',
          signature: parsed.signature || '',
          onlySubscribed: typeof parsed.onlySubscribed === 'boolean' ? parsed.onlySubscribed : null,
          showRealPaths: !!parsed.showRealPaths,
          folderNames: parsed.folderNames && typeof parsed.folderNames === 'object' ? parsed.folderNames : {},
          specialFolders: {
            sent: parsed.specialFolders?.sent || '',
            drafts: parsed.specialFolders?.drafts || '',
            trash: parsed.specialFolders?.trash || ''
          },
          trustedImageSenders: Array.isArray(parsed.trustedImageSenders)
            ? Array.from(new Set(parsed.trustedImageSenders.map((s) => String(s || '').trim().toLowerCase()).filter(Boolean)))
            : []
        };
      }
    } catch {}
    return {
      displayName: state.prefs.displayName || '',
      signature: state.prefs.signature || '',
      onlySubscribed: null,
      showRealPaths: false,
      folderNames: {},
      specialFolders: { sent: '', drafts: '', trash: '' },
      trustedImageSenders: []
    };
  }

  function saveAccountPrefs(email, acctPrefs) {
    const key = ACCT_PREFS_PREFIX + String(email || '').toLowerCase();
    try { localStorage.setItem(key, JSON.stringify(acctPrefs)); } catch {}
  }

  function currentLang() {
    const l = state.prefs.lang || state.config?.defaultLanguage || (navigator.language?.startsWith('de') ? 'de' : 'en');
    return l === 'en' ? 'en' : 'de';
  }

  function t(key, vars) {
    const dict = I18N[currentLang()] || I18N.de;
    let str = dict[key] ?? I18N.en[key] ?? key;
    if (vars) {
      for (const [k, v] of Object.entries(vars)) {
        str = str.replace(`{${k}}`, String(v));
      }
    }
    return str;
  }

  function updateSortOrderButton() {
    const btn = $('btnSortOrder');
    if (!btn) return;
    btn.textContent = state.sortOrder === 'asc' ? t('sortOldest') : t('sortNewest');
    btn.classList.toggle('active', state.sortOrder === 'asc');
  }

  function applyI18n() {
    document.documentElement.lang = currentLang();
    document.querySelectorAll('[data-i18n]').forEach((el) => {
      el.textContent = t(el.dataset.i18n);
    });
    document.querySelectorAll('[data-i18n-ph]').forEach((el) => {
      el.placeholder = t(el.dataset.i18nPh);
    });
    document.querySelectorAll('[data-i18n-title]').forEach((el) => {
      el.title = t(el.dataset.i18nTitle);
    });
    updateSortOrderButton();
    renderAccountSwitcher();
    updatePwaInstallUi();
    if (state.activeMessage) {
      updateForwardButtons(state.activeMessage);
      updateReaderStarBtn(state.activeMessage.isFlagged);
    }
    renderConnectionBanner();
  }

  function applyTheme() {
    const mode = state.prefs.theme || 'system';
    const isDark = mode === 'dark' || (mode === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);
    document.documentElement.dataset.theme = isDark ? 'dark' : 'light';
    const meta = $('metaThemeColor');
    if (meta) meta.setAttribute('content', isDark ? '#181b22' : '#ffffff');
  }

  function updateTabTitle() {
    const brand = state.config?.brandTitle || 'nextxch-litewebmail';
    if (!state.session) {
      document.title = brand;
      return;
    }
    const inbox = state.folders.find((f) => f.role === 'inbox');
    const unread = inbox?.unreadCount || 0;
    document.title = `${unread > 0 ? `(${unread}) ` : ''}${state.session.email} - ${brand}`;
  }

  function renderConnectionBanner() {
    const mode = state.liveState;
    const isExpired = mode === 'expired';
    const show = (Boolean(state.session) || isExpired) && (mode === 'offline' || mode === 'reconnecting' || isExpired);
    const isReconn = mode === 'reconnecting';
    const text = !show
      ? ''
      : isExpired
        ? t('connModalExpiredTitle')
        : isReconn
          ? t('connReconnecting')
          : (navigator.onLine === false ? t('connBrowserOffline') : t('connLostOffline'));

    for (const [bannerId, textId, btnId] of [
      ['connectionBanner', 'connectionBannerText', 'btnReconnectNow'],
      ['composeOfflineBanner', 'composeOfflineText', 'btnComposeReconnect']
    ]) {
      const el = $(bannerId);
      const txtEl = $(textId);
      const btnEl = $(btnId);
      if (!el) continue;
      el.classList.toggle('hidden', !show);
      el.classList.toggle('is-offline', show && !isReconn);
      el.classList.toggle('is-reconnecting', show && isReconn);
      if (txtEl) txtEl.textContent = text;
      if (btnEl) {
        btnEl.classList.toggle('hidden', isExpired);
        btnEl.disabled = state.reconnectingNow;
        btnEl.textContent = state.reconnectingNow ? t('reconnectingBtn') : t('reconnectNow');
      }
    }

    renderConnectionModal();
  }

  function renderConnectionModal() {
    const modal = $('connectionModal');
    if (!modal) return;
    const mode = state.liveState;
    const isExpired = mode === 'expired';
    const composeOpen = !$('composeModal').classList.contains('hidden');
    const shouldShow = (isExpired || (Boolean(state.session) && (mode === 'offline' || (mode === 'reconnecting' && state.connModalVisible))))
      && !(composeOpen && state.connModalDismissedForCompose);

    modal.classList.toggle('hidden', !shouldShow);
    if (!shouldShow) return;

    const icon = $('connModalIcon');
    const title = $('connModalTitle');
    const msg = $('connModalMsg');
    const meta = $('connModalMeta');
    const retryBtn = $('btnConnModalRetry');
    const composeWrap = $('connModalComposeWrap');

    if (isExpired) {
      icon.className = 'conn-modal-icon is-expired';
      icon.innerHTML = '<svg viewBox="0 0 24 24"><rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/></svg>';
      title.textContent = t('connModalExpiredTitle');
      msg.textContent = t('connModalExpiredMsg');
      meta.textContent = state.expiredSessionEmail || t('connModalExpiredMeta');
      meta.classList.remove('hidden');
      retryBtn.classList.add('hidden');
    } else if (mode === 'reconnecting' || state.reconnectingNow) {
      icon.className = 'conn-modal-icon is-waiting';
      icon.innerHTML = '<span class="conn-modal-spinner"></span>';
      title.textContent = t('connModalWaitingTitle');
      msg.textContent = navigator.onLine === false ? t('connModalBrowserOfflineMsg') : t('connModalWaitingMsg');
      meta.textContent = t('connModalAttemptMeta', { n: Math.max(1, state.reconnectAttempts) });
      meta.classList.remove('hidden');
      retryBtn.classList.remove('hidden');
      retryBtn.disabled = state.reconnectingNow;
      retryBtn.textContent = state.reconnectingNow ? t('reconnectingBtn') : t('reconnectNow');
    } else {
      icon.className = 'conn-modal-icon is-offline';
      icon.innerHTML = navigator.onLine === false
        ? '<svg viewBox="0 0 24 24"><path d="M12 9v4"/><path d="M12 17h.01"/><path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0Z"/></svg>'
        : '<span class="conn-modal-spinner"></span>';
      title.textContent = navigator.onLine === false ? t('connModalOfflineTitle') : t('connModalWaitingTitle');
      msg.textContent = navigator.onLine === false ? t('connModalBrowserOfflineMsg') : t('connModalWaitingMsg');
      meta.textContent = navigator.onLine === false
        ? t('connModalWaitingNetMeta')
        : t('connModalAttemptMeta', { n: Math.max(1, state.reconnectAttempts) });
      meta.classList.remove('hidden');
      retryBtn.classList.remove('hidden');
      retryBtn.disabled = state.reconnectingNow;
      retryBtn.textContent = state.reconnectingNow ? t('reconnectingBtn') : t('reconnectNow');
    }

    if (composeWrap) {
      composeWrap.classList.toggle('hidden', !composeOpen);
    }
  }

  function scheduleAutoReconnect() {
    clearTimeout(state.reconnectTimer);
    if (!state.session || !state.token || state.liveState === 'online' || state.liveState === 'expired') return;
    state.reconnectTimer = setTimeout(() => {
      if (state.session && state.token && state.liveState !== 'online' && state.liveState !== 'expired' && navigator.onLine !== false) {
        reconnectLive({ manual: false });
      } else if (state.session && state.token && state.liveState !== 'online' && state.liveState !== 'expired') {
        scheduleAutoReconnect();
      }
    }, 4000);
  }

  function setLiveState(mode) {
    if (mode === 'connecting' && navigator.onLine === false) {
      mode = 'offline';
    }
    const prev = state.liveState;
    state.liveState = mode;

    const dot = $('liveDot');
    if (dot) {
      const dotMode = mode === 'connecting' ? 'reconnecting' : (mode === 'expired' ? 'offline' : mode);
      dot.classList.remove('online', 'reconnecting', 'offline');
      dot.classList.add(dotMode);
      dot.title = dotMode === 'online'
        ? t('liveConnected')
        : dotMode === 'reconnecting'
          ? t('liveReconnecting')
          : t('liveOffline');
    }

    if (mode === 'expired') {
      clearTimeout(state.reconnectTimer);
      clearTimeout(state.connModalDelayTimer);
      state.reconnectTimer = null;
      state.connModalVisible = true;
    } else if (mode === 'offline') {
      clearTimeout(state.connModalDelayTimer);
      if (state.session) {
        state.wasDisconnected = true;
        state.connModalVisible = true;
        if (state.reconnectAttempts === 0) state.reconnectAttempts = 1;
      }
      scheduleAutoReconnect();
      if (!$('composeModal').classList.contains('hidden') && getComposeSnapshot() !== state.composeSavedSnapshot) {
        state.composePendingAutosave = true;
        setComposeDraftStatus('is-warn', t('draftOfflinePending'));
      }
    } else if (mode === 'reconnecting') {
      if (state.session) {
        state.wasDisconnected = true;
        if (state.reconnectAttempts === 0) state.reconnectAttempts = 1;
        if (!state.connModalVisible) {
          clearTimeout(state.connModalDelayTimer);
          state.connModalDelayTimer = setTimeout(() => {
            if (state.session && (state.liveState === 'reconnecting' || state.liveState === 'offline')) {
              state.connModalVisible = true;
              renderConnectionModal();
            }
          }, 1500);
        }
      }
    } else if (mode === 'online') {
      clearTimeout(state.reconnectTimer);
      clearTimeout(state.connModalDelayTimer);
      state.reconnectTimer = null;
      state.reconnectAttempts = 0;
      state.connModalVisible = false;
      state.connModalDismissedForCompose = false;
      state.expiredSessionEmail = '';
      if (state.wasDisconnected && prev !== 'online') {
        state.wasDisconnected = false;
        showToast(t('connRestored'));
        scheduleRealtimeRefresh();
        if (state.composePendingAutosave && !$('composeModal').classList.contains('hidden')) {
          runComposeAutosave();
        }
      }
    } else {
      clearTimeout(state.reconnectTimer);
      clearTimeout(state.connModalDelayTimer);
      state.reconnectTimer = null;
      state.connModalVisible = false;
    }

    renderConnectionBanner();
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = $('toast');
    el.textContent = msg;
    el.classList.remove('hidden');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add('hidden'), 3500);
  }

  let activeDialogResolve = null;

  function dialogIconSvg(icon) {
    if (icon === 'folder') {
      return '<svg viewBox="0 0 24 24"><path d="M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z"/></svg>';
    }
    if (icon === 'warning') {
      return '<svg viewBox="0 0 24 24"><path d="M12 9v4"/><path d="M12 17h.01"/><path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0Z"/></svg>';
    }
    return '<svg viewBox="0 0 24 24"><path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6"/><path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/><path d="M10 11v6M14 11v6"/></svg>';
  }

  function closeDialog(result) {
    const modal = $('dialogModal');
    if (modal.classList.contains('hidden')) return;
    modal.classList.add('hidden');
    const resolve = activeDialogResolve;
    activeDialogResolve = null;
    if (resolve) resolve(result);
  }

  function showConfirmDialog({ title, message, detail = '', hint = '', confirmLabel, tone = 'danger', icon = 'trash' }) {
    if (activeDialogResolve) closeDialog(false);
    return new Promise((resolve) => {
      activeDialogResolve = resolve;
      const ico = $('dialogIcon');
      ico.className = `dialog-icon ${tone}`;
      ico.innerHTML = dialogIconSvg(icon);
      $('dialogTitle').textContent = title || '';
      $('dialogMessage').textContent = message || '';

      const detEl = $('dialogDetail');
      detEl.textContent = detail || '';
      detEl.classList.toggle('hidden', !detail);

      const hintEl = $('dialogHint');
      hintEl.textContent = hint || '';
      hintEl.classList.toggle('hidden', !hint);

      $('dialogInputWrap').classList.add('hidden');
      $('btnDialogCancel').textContent = t('cancel');

      const okBtn = $('btnDialogConfirm');
      okBtn.textContent = confirmLabel || t('delete');
      okBtn.className = tone === 'danger' ? 'btn btn-danger' : (tone === 'warning' ? 'btn btn-amber' : 'btn btn-primary');

      $('dialogModal').classList.remove('hidden');
      // For irreversible destructive actions focus Cancel; for reversible trash move focus Confirm
      if (tone === 'danger') $('btnDialogCancel').focus();
      else okBtn.focus();
    });
  }

  function showPromptDialog({ title, message, initialValue = '', confirmLabel, placeholder = '' }) {
    if (activeDialogResolve) closeDialog(null);
    return new Promise((resolve) => {
      activeDialogResolve = resolve;
      const ico = $('dialogIcon');
      ico.className = 'dialog-icon primary';
      ico.innerHTML = dialogIconSvg('folder');
      $('dialogTitle').textContent = title || '';
      $('dialogMessage').textContent = message || '';
      $('dialogDetail').classList.add('hidden');
      $('dialogHint').classList.add('hidden');

      const inp = $('dialogInput');
      inp.value = initialValue || '';
      inp.placeholder = placeholder || '';
      $('dialogInputWrap').classList.remove('hidden');
      $('btnDialogCancel').textContent = t('cancel');

      const okBtn = $('btnDialogConfirm');
      okBtn.textContent = confirmLabel || t('save');
      okBtn.className = 'btn btn-primary';

      $('dialogModal').classList.remove('hidden');
      inp.focus();
      inp.select();
    });
  }

  async function api(url, opts = {}) {
    const { skipAuth = false, tokenOverride = '', ...fetchOpts } = opts;
    const headers = Object.assign({}, fetchOpts.headers || {});
    const authToken = tokenOverride || (skipAuth ? '' : state.token);
    if (authToken) {
      headers['Authorization'] = `Bearer ${authToken}`;
    }
    if (fetchOpts.method && fetchOpts.method !== 'GET' && fetchOpts.method !== 'HEAD') {
      Object.assign(headers, CSRF_HEADER);
    }
    if (fetchOpts.json !== undefined) {
      headers['Content-Type'] = 'application/json';
      fetchOpts.body = JSON.stringify(fetchOpts.json);
      delete fetchOpts.json;
    }
    let res;
    try {
      res = await fetch(url, { ...fetchOpts, headers });
    } catch (err) {
      if (err && err.name === 'AbortError') throw err;
      if (state.session && !skipAuth && !tokenOverride) {
        setLiveState('offline');
      }
      throw new Error(t('connNetworkErr'));
    }
    if (res.status === 401 && !skipAuth && !tokenOverride && !url.includes('/api/auth/login') && !url.includes('/api/auth/me') && !url.includes('/api/auth/ping')) {
      await handleActiveSessionExpired();
      throw new Error('Session expired');
    }
    if ((res.status === 502 || res.status === 503 || res.status === 504) && state.session && !skipAuth && !tokenOverride) {
      setLiveState('offline');
      throw new Error(t('connNetworkErr'));
    }
    const ct = res.headers.get('content-type') || '';
    const data = ct.includes('application/json') ? await res.json() : null;
    if (!res.ok) {
      throw new Error(data?.message || data?.error || `HTTP ${res.status}`);
    }
    if (state.session && !skipAuth && !tokenOverride && state.liveState === 'offline' && !url.includes('/api/auth/ping') && !url.includes('/api/realtime/ticket')) {
      reconnectLive({ manual: false });
    }
    return data;
  }

  async function downloadProtectedFile(url, fallbackName, triggerBtn = null) {
    if (triggerBtn) triggerBtn.disabled = true;
    try {
      const headers = {};
      if (state.token) headers['Authorization'] = `Bearer ${state.token}`;
      const res = await fetch(url, { headers });
      if (res.status === 401) { await handleActiveSessionExpired(); return; }
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const blob = await res.blob();
      const cd = res.headers.get('content-disposition') || '';
      const match = cd.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i);
      const fileName = match ? decodeURIComponent(match[1] || match[2]) : fallbackName;
      const objUrl = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = objUrl;
      a.download = fileName || 'download';
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(objUrl), 60000);
    } catch (e) {
      showToast(e.message);
    } finally {
      if (triggerBtn) triggerBtn.disabled = false;
    }
  }

  // Real-time SignalR connection (tab-scoped Bearer token + IMAP IDLE push)
  async function stopSignalR({ preserveBanner = false } = {}) {
    clearTimeout(state.hubRefreshTimer);
    clearTimeout(state.reconnectTimer);
    state.reconnectTimer = null;
    if (!preserveBanner) {
      state.wasDisconnected = false;
      setLiveState('connecting');
    }
    if (state.hub) {
      const old = state.hub;
      old.__nxStoppedByApp = true;
      state.hub = null;
      try { await old.stop(); } catch {}
    }
  }

  async function reconnectLive({ manual = false } = {}) {
    if (state.reconnectingNow || !state.session || !state.token || state.liveState === 'expired') return;
    if (navigator.onLine === false) {
      setLiveState('offline');
      if (manual) showToast(t('connStillOffline'));
      return;
    }
    state.reconnectingNow = true;
    state.reconnectAttempts++;
    setLiveState('reconnecting');
    try {
      const ping = await fetch('/api/auth/ping', {
        headers: { 'Authorization': `Bearer ${state.token}` },
        cache: 'no-store'
      });
      if (ping.status === 401) {
        state.reconnectingNow = false;
        await handleActiveSessionExpired();
        return;
      }
      if (!ping.ok) throw new Error(`HTTP ${ping.status}`);
      if (!state.hub || state.hub.state !== signalR.HubConnectionState.Connected) {
        await startSignalR({ isReconnect: true });
      } else {
        setLiveState('online');
      }
    } catch {
      setLiveState('offline');
      if (manual) showToast(t('connStillOffline'));
    } finally {
      state.reconnectingNow = false;
      renderConnectionBanner();
    }
  }

  async function startSignalR({ isReconnect = false } = {}) {
    await stopSignalR({ preserveBanner: isReconnect });
    if (!state.token || typeof signalR === 'undefined') return;
    if (navigator.onLine === false) {
      setLiveState('offline');
      return;
    }
    if (!isReconnect) setLiveState('connecting');

    const conn = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/mail', {
        // Fetch a short-lived single-use ticket so the full Bearer session token never touches WebSocket URLs or server logs
        accessTokenFactory: async () => {
          if (!state.token) return '';
          const res = await api('/api/realtime/ticket', { method: 'POST' });
          return res?.ticket || '';
        }
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 15000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    conn.on('NewMail', (evt) => {
      showToast(t('newMailArrived', { n: evt?.newCount || 1 }));
      scheduleRealtimeRefresh();
    });

    conn.on('MailboxChanged', (evt) => {
      // Opening an email in this tab already updated read state & badge optimistically;
      // and autosaving a draft while viewing another folder only needs folder count sync.
      const isReadEcho = evt?.reason === 'message_read' && evt?.folder === state.currentFolder;
      const isOtherFolderDraft = evt?.reason === 'draft_saved'
        && (!evt?.folder || evt.folder.toLowerCase() !== state.currentFolder.toLowerCase());
      scheduleRealtimeRefresh(!isReadEcho && !isOtherFolderDraft);
    });

    conn.onreconnecting(() => {
      if (state.hub === conn && !conn.__nxStoppedByApp) setLiveState('reconnecting');
    });
    conn.onreconnected(() => {
      if (state.hub === conn && !conn.__nxStoppedByApp) {
        setLiveState('online');
        scheduleRealtimeRefresh();
      }
    });
    conn.onclose(() => {
      if (state.hub === conn && !conn.__nxStoppedByApp && state.session) {
        setLiveState('offline');
      }
    });

    state.hub = conn;
    try {
      await conn.start();
      if (state.hub === conn && !conn.__nxStoppedByApp) setLiveState('online');
    } catch {
      if (state.hub === conn && !conn.__nxStoppedByApp && state.session) setLiveState('offline');
    }
  }

  function scheduleRealtimeRefresh(includeMessages = true) {
    if (!state.session) return;
    clearTimeout(state.hubRefreshTimer);
    state.hubRefreshTimer = setTimeout(async () => {
      if (!state.session) return;
      await loadFolders(true);
      // Do not automatically re-run expensive IMAP SEARCH when user is viewing search results
      if (includeMessages && !state.query) {
        await loadMessages(true);
      }
    }, 250);
  }

  function fmtBytes(bytes) {
    if (!bytes || bytes <= 0) return '0 B';
    const units = ['B', 'KB', 'MB', 'GB'];
    let v = bytes;
    let i = 0;
    while (v >= 1024 && i < units.length - 1) { v /= 1024; i++; }
    return `${v < 10 && i > 0 ? v.toFixed(1) : Math.round(v)} ${units[i]}`;
  }

  const dateFmtCache = new Map();
  function getDateFmt(key, loc, opts) {
    const cacheKey = `${loc}:${key}`;
    let fmt = dateFmtCache.get(cacheKey);
    if (!fmt) {
      fmt = new Intl.DateTimeFormat(loc, opts);
      dateFmtCache.set(cacheKey, fmt);
    }
    return fmt;
  }

  function fmtDateShort(iso) {
    const d = new Date(iso);
    const now = new Date();
    const loc = currentLang() === 'de' ? 'de-DE' : 'en-US';
    if (d.getDate() === now.getDate() && d.getMonth() === now.getMonth() && d.getFullYear() === now.getFullYear()) {
      return getDateFmt('time', loc, { hour: '2-digit', minute: '2-digit' }).format(d);
    }
    if (d.getFullYear() === now.getFullYear()) {
      return getDateFmt('dayMonth', loc, { day: '2-digit', month: '2-digit' }).format(d);
    }
    return getDateFmt('dmy', loc, { day: '2-digit', month: '2-digit', year: '2-digit' }).format(d);
  }

  function fmtDateFull(iso) {
    const d = new Date(iso);
    const loc = currentLang() === 'de' ? 'de-DE' : 'en-US';
    return getDateFmt('full', loc, { dateStyle: 'medium', timeStyle: 'short' }).format(d);
  }

  function autoFolderDisplayName(f) {
    if (f.role === 'inbox') return I18N[currentLang()].folderRoles.inbox;
    const roleMap = I18N[currentLang()].folderRoles;
    if (f.depth === 0 && roleMap[f.role]) {
      const visible = getSidebarFolders();
      const sameRoleCount = visible.filter((x) => x.depth === 0 && x.role === f.role).length;
      if (sameRoleCount === 1) return roleMap[f.role];
    }
    return f.name;
  }

  function folderDisplayName(f) {
    const custom = state.acctPrefs?.folderNames?.[f.fullName];
    if (custom && custom.trim()) return custom.trim();
    return autoFolderDisplayName(f);
  }

  function isOnlySubscribedEffective() {
    if (typeof state.acctPrefs?.onlySubscribed === 'boolean') {
      return state.acctPrefs.onlySubscribed;
    }
    // Smart default: if the IMAP server actually has subscribed non-INBOX folders, filter by subscriptions;
    // otherwise show all folders so fresh/legacy mailboxes without LSUB never look empty.
    return state.folders.some((f) => f.role !== 'inbox' && f.isSubscribed);
  }

  function getSidebarFolders() {
    if (!isOnlySubscribedEffective()) return state.folders;
    const filtered = state.folders.filter((f) => f.role === 'inbox' || f.isSubscribed || f.fullName === state.currentFolder);
    return filtered.length > 0 ? filtered : state.folders;
  }

  function isTrashFolder(folderObj) {
    if (!folderObj) return false;
    const mapped = state.acctPrefs?.specialFolders?.trash;
    if (mapped && folderObj.fullName.toLowerCase() === mapped.toLowerCase()) return true;
    return folderObj.role === 'trash';
  }

  function isSentOrDraftsFolder(folderObj) {
    if (!folderObj) return false;
    const mSent = state.acctPrefs?.specialFolders?.sent;
    const mDrafts = state.acctPrefs?.specialFolders?.drafts;
    const fn = folderObj.fullName.toLowerCase();
    if ((mSent && fn === mSent.toLowerCase()) || (mDrafts && fn === mDrafts.toLowerCase())) return true;
    return folderObj.role === 'sent' || folderObj.role === 'drafts';
  }

  function folderIconSvg(role) {
    const paths = {
      inbox: '<path d="M22 12h-6l-2 3h-4l-2-3H2"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>',
      drafts: '<path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z"/>',
      sent: '<path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/>',
      junk: '<path d="M12 9v4"/><path d="M12 17h.01"/><path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0Z"/>',
      trash: '<path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6"/><path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>',
      archive: '<rect x="2" y="4" width="20" height="5" rx="1"/><path d="M4 9v9a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9"/><path d="M10 13h4"/>',
      custom: '<path d="M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z"/>'
    };
    return `<svg viewBox="0 0 24 24">${paths[role] || paths.custom}</svg>`;
  }

  async function showLogin({ addMode = false, prefillEmail = '' } = {}) {
    closeAccountMenu();
    closeMobileSidebar();
    state.addingAccount = !!addMode;

    if (!addMode) {
      closeComposeModal();
      if (state.messagesAbort) {
        state.messagesAbort.abort();
        state.messagesAbort = null;
      }
      if (state.detailAbort) {
        state.detailAbort.abort();
        state.detailAbort = null;
      }
      await stopSignalR();
      saveTabToken('');
      state.session = null;
      state.activeMessage = null;
      state.detailCache.clear();
      state.folders = [];
      state.query = '';
      state.searchScope = 'headers';
      $('searchInput').value = '';
      $('btnClearSearch').classList.add('hidden');
      updateSearchStatusBar();
      updateTabTitle();
    } else {
      await stopSignalR();
    }

    const canCancel = addMode && (!!state.session || state.accounts.length > 0);
    $('addAccountBanner').classList.toggle('hidden', !canCancel);
    renderLoginSavedAccounts();
    $('loginError').classList.add('hidden');
    $('appView').classList.add('hidden');
    $('loginView').classList.remove('hidden');
    $('loginEmail').value = prefillEmail || '';
    $('loginPassword').value = '';
    if (prefillEmail) $('loginPassword').focus();
    else $('loginEmail').focus();
  }

  async function cancelAddAccount() {
    state.addingAccount = false;
    $('addAccountBanner').classList.add('hidden');
    if (state.session && state.token) {
      $('loginView').classList.add('hidden');
      $('appView').classList.remove('hidden');
      renderAccountSwitcher();
      await startSignalR();
      return;
    }
    if (state.accounts.length > 0) {
      await switchToAccount(state.accounts[0]);
    }
  }

  async function handleActiveSessionExpired() {
    if (state.liveState === 'expired') return;
    const deadToken = state.token;
    const deadEmail = state.session?.email || state.accounts.find((a) => a.token === deadToken)?.email || '';
    removeAccountByToken(deadToken);
    saveTabToken('');
    state.expiredSessionEmail = deadEmail;
    await stopSignalR({ preserveBanner: true });
    state.session = null;
    if (state.accounts.length > 0 && $('composeModal').classList.contains('hidden')) {
      if (deadEmail) showToast(t('accountSessionExpired', { email: deadEmail }));
      await switchToAccount(state.accounts[0]);
      return;
    }
    // Show blocking Session-Expired modal with Reload & Go-to-Login instead of silently breaking the workspace
    setLiveState('expired');
  }

  async function switchToAccount(acct, { silent = false } = {}) {
    if (!acct || !acct.token) return;
    closeAccountMenu();
    closeMobileSidebar();

    if (state.token && state.session) {
      updateAccountMeta(state.token, { lastFolder: state.currentFolder });
    }

    if (acct.token === state.token && state.session) {
      if (state.addingAccount) await cancelAddAccount();
      return;
    }

    closeComposeModal();
    if (state.messagesAbort) {
      state.messagesAbort.abort();
      state.messagesAbort = null;
    }
    if (state.detailAbort) {
      state.detailAbort.abort();
      state.detailAbort = null;
    }
    await stopSignalR();

    state.addingAccount = false;
    state.activeMessage = null;
    state.selectedUids.clear();
    state.detailCache.clear();
    state.folders = [];
    state.messages = [];
    state.query = '';
    state.searchScope = 'headers';
    state.filter = 'all';
    state.page = 1;
    state.currentFolder = acct.lastFolder || 'INBOX';
    $('searchInput').value = '';
    $('btnClearSearch').classList.add('hidden');
    document.querySelectorAll('.filter-chip').forEach((b) => b.classList.toggle('active', b.dataset.filter === 'all'));
    updateSearchStatusBar();
    clearReader();

    saveTabToken(acct.token);
    setLastAccountEmail(acct.email);

    try {
      const me = await api('/api/auth/me');
      upsertAccount(me.email, acct.token);
      await enterWorkspace(me);
      if (!silent) showToast(t('switchedToAccount', { email: me.email }));
    } catch {
      removeAccountByToken(acct.token);
      saveTabToken('');
      state.session = null;
      showToast(t('accountSessionExpired', { email: acct.email }));
      await showLogin({ addMode: state.accounts.length > 0, prefillEmail: acct.email });
    }
  }

  async function revokeTokenOnServer(token) {
    if (!token) return;
    try {
      await fetch('/api/auth/logout', {
        method: 'POST',
        headers: { 'Authorization': `Bearer ${token}`, ...CSRF_HEADER }
      });
    } catch {}
  }

  async function logoutAccount(targetAcct) {
    const acct = targetAcct || state.accounts.find((a) => a.token === state.token) || (state.token ? { email: state.session?.email || '', token: state.token } : null);
    if (!acct) {
      await showLogin({ addMode: false });
      return;
    }
    closeAccountMenu();
    const wasActive = acct.token === state.token;
    await revokeTokenOnServer(acct.token);
    removeAccountByToken(acct.token);

    if (!wasActive) {
      showToast(t('accountSignedOut', { email: acct.email }));
      return;
    }

    saveTabToken('');
    state.session = null;
    if (state.accounts.length > 0) {
      await switchToAccount(state.accounts[0]);
      return;
    }
    await showLogin({ addMode: false });
  }

  async function logoutAllAccounts() {
    closeAccountMenu();
    const count = state.accounts.length;
    if (count < 2) {
      await logoutAccount();
      return;
    }
    const ok = await showConfirmDialog({
      title: t('logoutAllTitle'),
      message: t('logoutAllMsg', { n: count }),
      confirmLabel: t('logoutAll'),
      tone: 'danger',
      icon: 'warning'
    });
    if (!ok) return;

    const tokens = state.accounts.map((a) => a.token);
    if (state.token && !tokens.includes(state.token)) tokens.push(state.token);
    await Promise.all(tokens.map((tok) => revokeTokenOnServer(tok)));
    state.accounts = [];
    saveAccounts();
    setLastAccountEmail('');
    await showLogin({ addMode: false });
  }

  async function pingBackgroundAccounts() {
    if (document.hidden || state.accounts.length === 0) return;
    const others = state.accounts.filter((a) => a.token !== state.token);
    if (others.length === 0) return;
    let changed = false;
    await Promise.all(others.map(async (acct) => {
      try {
        const res = await fetch('/api/auth/ping', {
          headers: { 'Authorization': `Bearer ${acct.token}` }
        });
        if (res.status === 401) {
          state.accounts = state.accounts.filter((x) => x.token !== acct.token);
          changed = true;
        }
      } catch {}
    }));
    if (changed) {
      saveAccounts();
      renderAccountSwitcher();
    }
  }

  async function enterWorkspace(session) {
    state.session = session;
    state.addingAccount = false;
    state.acctPrefs = loadAccountPrefs(session.email);
    upsertAccount(session.email, state.token, { lastFolder: state.currentFolder });
    $('addAccountBanner').classList.add('hidden');
    $('loginView').classList.add('hidden');
    $('appView').classList.remove('hidden');
    renderAccountSwitcher();
    updateQuota(session.quotaUsedBytes, session.quotaLimitBytes);
    await loadFolders();
    await loadMessages();
    updateTabTitle();
    await startSignalR();
  }

  function updateQuota(used, limit) {
    const box = $('quotaBox');
    if (limit && limit > 0) {
      const pct = Math.min(100, Math.round(((used || 0) / limit) * 100));
      $('quotaText').textContent = `${fmtBytes(used || 0)} / ${fmtBytes(limit)}`;
      $('quotaBar').style.width = `${pct}%`;
      box.classList.remove('hidden');
    } else {
      box.classList.add('hidden');
    }
  }

  async function loadFolders(silent = false) {
    try {
      state.folders = await api('/api/folders');
      if (!state.folders.some((f) => f.fullName.toLowerCase() === state.currentFolder.toLowerCase())) {
        state.currentFolder = state.folders[0]?.fullName || 'INBOX';
      }
      renderFolders();
      renderMoveDropdowns();
      const inbox = state.folders.find((f) => f.role === 'inbox');
      if (state.token) {
        updateAccountMeta(state.token, {
          unreadCount: inbox ? inbox.unreadCount : 0,
          lastFolder: state.currentFolder
        });
        renderAccountSwitcher();
      }
      updateTabTitle();
    } catch (e) {
      if (!silent) showToast(e.message);
    }
  }

  function renderFolders() {
    const list = $('folderList');
    const frag = document.createDocumentFragment();
    const visibleFolders = getSidebarFolders();
    const showPaths = !!state.acctPrefs?.showRealPaths;
    for (const f of visibleFolders) {
      const el = document.createElement('div');
      el.className = 'folder-item' + (f.fullName === state.currentFolder ? ' active' : '');
      el.title = `${folderDisplayName(f)} (${f.fullName})`;
      el.style.paddingLeft = `${10 + f.depth * 14}px`;
      const displayLabel = folderDisplayName(f);
      const showSubPath = showPaths && displayLabel.toLowerCase() !== f.fullName.toLowerCase();
      el.innerHTML = `${folderIconSvg(f.role)}<span class="folder-label-wrap"><span class="folder-label"></span>${showSubPath ? '<span class="folder-real-sub"></span>' : ''}</span>`;
      el.querySelector('.folder-label').textContent = displayLabel;
      if (showSubPath) {
        el.querySelector('.folder-real-sub').textContent = f.fullName;
      }

      if (f.unreadCount > 0) {
        const badge = document.createElement('span');
        badge.className = 'folder-badge';
        badge.textContent = f.unreadCount > 999 ? '999+' : String(f.unreadCount);
        el.appendChild(badge);
      }

      if (f.role === 'custom') {
        const acts = document.createElement('span');
        acts.className = 'folder-actions';
        const btnRen = document.createElement('button');
        btnRen.type = 'button';
        btnRen.className = 'folder-act-btn';
        btnRen.innerHTML = '<svg viewBox="0 0 24 24" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z"/></svg>';
        btnRen.addEventListener('click', (ev) => { ev.stopPropagation(); renameFolder(f); });
        const btnDel = document.createElement('button');
        btnDel.type = 'button';
        btnDel.className = 'folder-act-btn';
        btnDel.textContent = '×';
        btnDel.addEventListener('click', (ev) => { ev.stopPropagation(); deleteFolder(f); });
        acts.append(btnRen, btnDel);
        el.appendChild(acts);
      }

      if (f.canSelect) {
        el.addEventListener('click', () => {
          state.currentFolder = f.fullName;
          state.page = 1;
          state.selectedUids.clear();
          state.selectionAnchorUid = null;
          state.focusedUid = null;
          state.shiftBaseSelectedUids = null;
          closeMobileSidebar();
          document.querySelector('.workspace').classList.remove('reading');
          renderFolders();
          renderMoveDropdowns();
          loadMessages();
        });

        el.addEventListener('dragenter', (ev) => {
          if (f.fullName === state.currentFolder) return;
          ev.preventDefault();
          if (ev.dataTransfer) ev.dataTransfer.dropEffect = 'move';
          el.classList.add('drag-over');
        });
        el.addEventListener('dragover', (ev) => {
          if (f.fullName === state.currentFolder) return;
          ev.preventDefault();
          if (ev.dataTransfer) ev.dataTransfer.dropEffect = 'move';
          el.classList.add('drag-over');
        });
        el.addEventListener('dragleave', (ev) => {
          if (ev.relatedTarget && el.contains(ev.relatedTarget)) return;
          el.classList.remove('drag-over');
        });
        el.addEventListener('drop', async (ev) => {
          ev.preventDefault();
          el.classList.remove('drag-over');
          const raw = ev.dataTransfer ? ev.dataTransfer.getData('text/plain') : '';
          let uids = raw
            ? raw.split(',').map((x) => parseInt(x, 10)).filter((n) => n > 0)
            : [];
          if (uids.length === 0 && state.draggingUids.length > 0) {
            uids = state.draggingUids.slice();
          }
          state.draggingUids = [];
          if (uids.length > 0 && f.fullName !== state.currentFolder) {
            await moveMessages(uids, f.fullName);
          }
        });
      }

      frag.appendChild(el);
    }
    list.replaceChildren(frag);

    const activeF = state.folders.find((f) => f.fullName === state.currentFolder);
    $('currentFolderTitle').textContent = activeF ? folderDisplayName(activeF) : state.currentFolder;
    const canEmpty = activeF && (isTrashFolder(activeF) || activeF.role === 'junk') && activeF.totalCount > 0;
    $('btnEmptyFolder').classList.toggle('hidden', !canEmpty);
  }

  function renderMoveDropdowns() {
    const moveFolders = getSidebarFolders();
    const menuList = $('readerMoveMenuList');
    if (menuList) {
      const frag = document.createDocumentFragment();
      for (const f of moveFolders) {
        if (!f.canSelect || f.fullName === state.currentFolder) continue;
        const item = document.createElement('button');
        item.type = 'button';
        item.className = 'rt-menu-item';
        item.setAttribute('role', 'menuitem');
        item.style.paddingLeft = `${9 + f.depth * 14}px`;
        item.innerHTML = `${folderIconSvg(f.role)}<span></span>`;
        item.querySelector('span').textContent = folderDisplayName(f);
        item.addEventListener('click', () => {
          closeReaderPopovers();
          if (state.activeMessage) moveMessages([state.activeMessage.uid], f.fullName);
        });
        frag.appendChild(item);
      }
      menuList.replaceChildren(frag);
    }
    if (!$('moveFolderModal')?.classList.contains('hidden')) {
      renderMoveFolderModalList();
    }
  }

  function updateSearchStatusBar() {
    const bar = $('searchStatusBar');
    const dot = $('mobileSearchDot');
    if (dot) dot.classList.toggle('hidden', !state.query);
    if (!bar) return;
    if (!state.query) {
      bar.classList.add('hidden');
      return;
    }
    const scopeLabel = state.searchScope === 'full' ? t('searchScopeFull') : t('searchScopeHeaders');
    $('searchStatusText').textContent = t('searchActiveLabel', { q: state.query, scope: scopeLabel });
    $('btnToggleSearchScope').textContent = state.searchScope === 'full' ? t('switchToHeaders') : t('switchToFullText');
    bar.classList.remove('hidden');
  }

  function renderMessageListLoading() {
    const wrap = $('messageList');
    wrap.innerHTML = '';
    const box = document.createElement('div');
    box.className = 'list-empty';
    const sp = document.createElement('div');
    sp.className = 'list-spinner';
    const txt = document.createElement('div');
    const activeF = state.folders.find((f) => f.fullName === state.currentFolder);
    const fname = activeF ? folderDisplayName(activeF) : state.currentFolder;
    txt.textContent = state.query
      ? t('searchingIn', { q: state.query, folder: fname })
      : t('loadingMessages');
    box.append(sp, txt);
    if (state.query) {
      const cancelBtn = document.createElement('button');
      cancelBtn.type = 'button';
      cancelBtn.className = 'btn btn-ghost btn-xs';
      cancelBtn.textContent = t('cancelSearch');
      cancelBtn.addEventListener('click', () => clearSearch());
      box.appendChild(cancelBtn);
    }
    wrap.appendChild(box);
  }

  function clearSearch() {
    $('searchInput').value = '';
    if ($('mobileSearchInput')) $('mobileSearchInput').value = '';
    state.query = '';
    state.searchScope = 'headers';
    state.page = 1;
    $('btnClearSearch').classList.add('hidden');
    updateSearchStatusBar();
    loadMessages();
  }

  async function loadMessages(silent = false) {
    if (state.messagesAbort) {
      state.messagesAbort.abort();
      state.messagesAbort = null;
    }
    const controller = new AbortController();
    state.messagesAbort = controller;
    const reqSeq = ++state.messagesReqSeq;

    updateSearchStatusBar();
    if (!silent) {
      renderMessageListLoading();
    }

    try {
      const qs = new URLSearchParams({
        folder: state.currentFolder,
        page: String(state.page),
        pageSize: String(state.pageSize),
        filter: state.filter,
        sort: state.sortOrder
      });
      if (state.query) {
        qs.set('q', state.query);
        qs.set('scope', state.searchScope);
      }
      const data = await api(`/api/messages?${qs.toString()}`, { signal: controller.signal });
      if (reqSeq !== state.messagesReqSeq) return;
      state.messages = data.messages || [];
      state.totalCount = data.totalCount || 0;
      if (state.page > 1 && state.messages.length === 0 && state.totalCount > 0) {
        state.page = Math.max(1, Math.ceil(state.totalCount / state.pageSize));
        loadMessages(silent);
        return;
      }
      renderMessageList();
    } catch (e) {
      if (e.name === 'AbortError' || reqSeq !== state.messagesReqSeq) return;
      if (!silent) {
        showToast(e.message);
        renderMessageList();
      }
    } finally {
      if (state.messagesAbort === controller) {
        state.messagesAbort = null;
      }
    }
  }

  function focusMessageListEl() {
    const el = $('messageList');
    if (el && document.activeElement !== el) {
      try { el.focus({ preventScroll: true }); } catch {}
    }
  }

  function scrollRowIntoView(uid) {
    if (!uid) return;
    const row = document.querySelector(`#messageList .msg-row[data-uid="${uid}"]`);
    if (row) row.scrollIntoView({ block: 'nearest' });
  }

  function syncSelectedRowsInDom() {
    const activeUid = state.activeMessage && state.activeMessage.folder === state.currentFolder
      ? state.activeMessage.uid
      : null;
    const showFocusRing = state.focusedUid !== null
      && (state.selectedUids.size > 0 || state.focusedUid !== activeUid);
    document.querySelectorAll('#messageList .msg-row').forEach((row) => {
      const uid = parseInt(row.dataset.uid || '0', 10);
      const isChecked = state.selectedUids.has(uid);
      row.classList.toggle('checked', isChecked);
      row.classList.toggle('focused', showFocusRing && uid === state.focusedUid);
      const chk = row.querySelector('.msg-check input[type="checkbox"]');
      if (chk) chk.checked = isChecked;
    });
    updateBulkBar();
  }

  function getActiveFolderUid() {
    return state.activeMessage && state.activeMessage.folder === state.currentFolder
      ? state.activeMessage.uid
      : null;
  }

  function selectRangeTo(targetUid) {
    if (state.messages.length === 0) return;
    const anchorUid = state.selectionAnchorUid ?? getActiveFolderUid() ?? state.focusedUid ?? targetUid;
    const idxA = state.messages.findIndex((x) => x.uid === anchorUid);
    const idxB = state.messages.findIndex((x) => x.uid === targetUid);
    if (idxA === -1 || idxB === -1) {
      state.selectedUids.add(targetUid);
      state.selectionAnchorUid = targetUid;
      state.focusedUid = targetUid;
      state.shiftBaseSelectedUids = null;
      syncSelectedRowsInDom();
      scrollRowIntoView(targetUid);
      return;
    }

    if (!state.shiftBaseSelectedUids) {
      state.shiftBaseSelectedUids = new Set(state.selectedUids);
    }
    state.selectedUids = new Set(state.shiftBaseSelectedUids);
    const lo = Math.min(idxA, idxB);
    const hi = Math.max(idxA, idxB);
    for (let i = lo; i <= hi; i++) {
      state.selectedUids.add(state.messages[i].uid);
    }
    state.selectionAnchorUid = anchorUid;
    state.focusedUid = targetUid;
    syncSelectedRowsInDom();
    scrollRowIntoView(targetUid);
  }

  function toggleSingleSelection(uid, { includeActiveWhenStarting = false, forceState = null } = {}) {
    state.shiftBaseSelectedUids = null;
    if (includeActiveWhenStarting && state.selectedUids.size === 0) {
      const activeUid = getActiveFolderUid();
      if (activeUid && activeUid !== uid && state.messages.some((m) => m.uid === activeUid)) {
        state.selectedUids.add(activeUid);
      }
    }
    const nextChecked = forceState !== null ? forceState : !state.selectedUids.has(uid);
    if (nextChecked) state.selectedUids.add(uid);
    else state.selectedUids.delete(uid);
    state.selectionAnchorUid = uid;
    state.focusedUid = uid;
    syncSelectedRowsInDom();
  }

  function moveListCursor(delta, extendSelection) {
    if (state.messages.length === 0) return;
    const curUid = state.focusedUid ?? getActiveFolderUid();
    const curIdx = curUid !== null ? state.messages.findIndex((m) => m.uid === curUid) : -1;
    let nextIdx;
    if (curIdx === -1) {
      nextIdx = delta > 0 ? 0 : state.messages.length - 1;
    } else {
      nextIdx = Math.max(0, Math.min(state.messages.length - 1, curIdx + delta));
    }
    const target = state.messages[nextIdx];
    if (!target) return;

    if (extendSelection) {
      if (curIdx === -1 && state.selectionAnchorUid === null) {
        state.selectionAnchorUid = target.uid;
      } else if (state.selectionAnchorUid === null) {
        state.selectionAnchorUid = curUid ?? target.uid;
      }
      selectRangeTo(target.uid);
      return;
    }

    state.focusedUid = target.uid;
    state.selectionAnchorUid = target.uid;
    state.shiftBaseSelectedUids = null;
    syncSelectedRowsInDom();
    scrollRowIntoView(target.uid);

    // When not in multi-select mode, open the navigated message smoothly (debounced while holding key)
    if (state.selectedUids.size === 0) {
      clearTimeout(state.kbdOpenTimer);
      state.kbdOpenTimer = setTimeout(() => {
        if (state.focusedUid === target.uid && state.selectedUids.size === 0) {
          openMessage(target.folder, target.uid, false);
        }
      }, 100);
    }
  }

  function clearSelection() {
    if (state.selectedUids.size === 0) return;
    state.selectedUids.clear();
    state.shiftBaseSelectedUids = null;
    syncSelectedRowsInDom();
  }

  function renderMessageList() {
    const wrap = $('messageList');
    wrap.innerHTML = '';
    $('listCountBadge').textContent = String(state.totalCount);

    const totalPages = Math.max(1, Math.ceil(state.totalCount / state.pageSize));
    $('pagerInfo').textContent = `${state.page} / ${totalPages}`;
    $('btnPrevPage').disabled = state.page <= 1;
    $('btnNextPage').disabled = state.page >= totalPages;

    updateBulkBar();

    if (state.messages.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'list-empty';
      if (state.query) {
        const activeF = state.folders.find((f) => f.fullName === state.currentFolder);
        const fname = activeF ? folderDisplayName(activeF) : state.currentFolder;
        const msg = document.createElement('div');
        msg.textContent = t('noSearchResults', { q: state.query, folder: fname });
        empty.appendChild(msg);
        if (state.searchScope !== 'full') {
          const fullBtn = document.createElement('button');
          fullBtn.type = 'button';
          fullBtn.className = 'btn btn-ghost btn-xs';
          fullBtn.textContent = t('switchToFullText');
          fullBtn.addEventListener('click', () => {
            state.searchScope = 'full';
            state.page = 1;
            loadMessages();
          });
          empty.appendChild(fullBtn);
        }
      } else {
        empty.textContent = t('noMessages');
      }
      wrap.appendChild(empty);
      return;
    }

    const activeUid = getActiveFolderUid();
    const showFocusRing = state.focusedUid !== null
      && (state.selectedUids.size > 0 || state.focusedUid !== activeUid);

    const frag = document.createDocumentFragment();
    for (const m of state.messages) {
      const isChecked = state.selectedUids.has(m.uid);
      const row = document.createElement('div');
      row.className = 'msg-row'
        + (!m.isSeen ? ' unread' : '')
        + (m.uid === activeUid ? ' selected' : '')
        + (isChecked ? ' checked' : '')
        + (showFocusRing && m.uid === state.focusedUid ? ' focused' : '');
      row.draggable = true;
      row.dataset.uid = String(m.uid);

      row.addEventListener('dragstart', (ev) => {
        const uids = state.selectedUids.has(m.uid) ? Array.from(state.selectedUids) : [m.uid];
        state.draggingUids = uids.slice();
        if (ev.dataTransfer) {
          ev.dataTransfer.setData('text/plain', uids.join(','));
          ev.dataTransfer.effectAllowed = 'move';
        }
        const ghost = document.createElement('div');
        ghost.className = 'drag-ghost';
        ghost.textContent = uids.length === 1 ? t('dragOneMail') : t('dragManyMails', { n: uids.length });
        document.body.appendChild(ghost);
        try { ev.dataTransfer?.setDragImage(ghost, 14, 14); } catch {}
        requestAnimationFrame(() => setTimeout(() => ghost.remove(), 80));
      });

      row.addEventListener('dragend', () => {
        state.draggingUids = [];
        document.querySelectorAll('#folderList .folder-item.drag-over').forEach((el) => el.classList.remove('drag-over'));
      });

      row.addEventListener('contextmenu', (ev) => {
        const uids = state.selectedUids.has(m.uid) ? Array.from(state.selectedUids) : [m.uid];
        openMsgContextMenu(ev, uids);
      });

      const chkWrap = document.createElement('div');
      chkWrap.className = 'msg-check';
      const chk = document.createElement('input');
      chk.type = 'checkbox';
      chk.checked = isChecked;
      chk.addEventListener('click', (ev) => {
        ev.stopPropagation();
        focusMessageListEl();
        if (ev.shiftKey) {
          selectRangeTo(m.uid);
        } else {
          toggleSingleSelection(m.uid, { forceState: chk.checked });
        }
      });
      chkWrap.addEventListener('click', (ev) => {
        ev.stopPropagation();
        if (ev.target === chk) return;
        focusMessageListEl();
        if (ev.shiftKey) {
          selectRangeTo(m.uid);
        } else {
          toggleSingleSelection(m.uid);
        }
      });
      chkWrap.appendChild(chk);

      const main = document.createElement('div');
      main.className = 'msg-main';

      const top = document.createElement('div');
      top.className = 'msg-top';
      if (!m.isSeen) {
        const dot = document.createElement('span');
        dot.className = 'msg-dot';
        top.appendChild(dot);
      }
      const from = document.createElement('span');
      from.className = 'msg-from';
      const activeFolderObj = state.folders.find((f) => f.fullName === state.currentFolder);
      const showTo = isSentOrDraftsFolder(activeFolderObj);
      from.textContent = showTo
        ? (m.toSummary || m.fromName || m.fromAddress)
        : (m.fromName || m.fromAddress || '?');

      const dt = document.createElement('span');
      dt.className = 'msg-date';
      dt.textContent = fmtDateShort(m.dateUtc);
      top.append(from, dt);

      const subRow = document.createElement('div');
      subRow.className = 'msg-subject-row';
      const sub = document.createElement('span');
      sub.className = 'msg-subject';
      sub.textContent = (m.isAnswered ? '↩ ' : '') + (m.subject || t('noSubject'));
      subRow.appendChild(sub);

      if (m.hasAttachments) {
        const att = document.createElement('span');
        att.className = 'att-ico';
        att.innerHTML = '<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m21.44 11.05-9.19 9.19a6 6 0 0 1-8.49-8.49l8.57-8.57A4 4 0 1 1 18 8.84l-8.59 8.57a2 2 0 0 1-2.83-2.83l8.49-8.48"/></svg>';
        subRow.appendChild(att);
      }

      const star = document.createElement('button');
      star.type = 'button';
      star.className = 'star-btn' + (m.isFlagged ? ' flagged' : '');
      star.setAttribute('aria-pressed', m.isFlagged ? 'true' : 'false');
      star.innerHTML = '<svg viewBox="0 0 24 24" width="14" height="14" fill="' + (m.isFlagged ? 'currentColor' : 'none') + '" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2"/></svg>';
      star.addEventListener('click', async (ev) => {
        ev.stopPropagation();
        await setFlags([m.uid], { flagged: !m.isFlagged });
      });
      subRow.appendChild(star);

      main.append(top, subRow);
      row.append(chkWrap, main);
      row.addEventListener('click', (ev) => {
        focusMessageListEl();
        if (ev.shiftKey) {
          ev.preventDefault();
          selectRangeTo(m.uid);
          return;
        }
        if (ev.ctrlKey || ev.metaKey) {
          ev.preventDefault();
          toggleSingleSelection(m.uid, { includeActiveWhenStarting: true });
          return;
        }
        if (window.innerWidth <= 768 && state.selectedUids.size > 0) {
          toggleSingleSelection(m.uid);
          return;
        }
        state.focusedUid = m.uid;
        state.selectionAnchorUid = m.uid;
        state.shiftBaseSelectedUids = null;
        openMessage(m.folder, m.uid, false);
      });
      frag.appendChild(row);
    }
    wrap.replaceChildren(frag);
  }

  function updateBulkBar() {
    const n = state.selectedUids.size;
    $('bulkBar').classList.toggle('hidden', n === 0);
    const cntEl = $('bulkCount');
    cntEl.textContent = String(n);
    cntEl.title = t('selectedCount', { n });

    const onPageSelected = state.messages.filter((m) => state.selectedUids.has(m.uid));
    const allChecked = state.messages.length > 0 && onPageSelected.length === state.messages.length;
    const chkAll = $('chkSelectAll');
    chkAll.checked = allChecked;
    chkAll.indeterminate = onPageSelected.length > 0 && !allChecked;

    const starBtn = $('btnBulkStar');
    if (starBtn) {
      const allFlagged = onPageSelected.length > 0 && onPageSelected.every((m) => m.isFlagged);
      starBtn.classList.toggle('is-flagged', allFlagged);
      const lbl = allFlagged ? t('unstar') : t('star');
      starBtn.title = lbl;
      starBtn.setAttribute('aria-label', lbl);
    }

    document.querySelectorAll('#bulkBar .bulk-btn').forEach((b) => {
      b.disabled = state.bulkBusy;
    });
  }

  function isTrustedImageSender(email) {
    const norm = String(email || '').trim().toLowerCase();
    if (!norm) return false;
    return (state.acctPrefs?.trustedImageSenders || []).includes(norm);
  }

  const DETAIL_CACHE_MAX = 20;
  function detailCacheKey(folder, uid) {
    return `${folder}\u0000${uid}`;
  }
  function cacheMessageDetail(detail) {
    if (!detail) return;
    const key = detailCacheKey(detail.folder, detail.uid);
    state.detailCache.delete(key);
    state.detailCache.set(key, detail);
    if (state.detailCache.size > DETAIL_CACHE_MAX) {
      const oldestKey = state.detailCache.keys().next().value;
      state.detailCache.delete(oldestKey);
    }
  }
  function invalidateCachedMessages(folder, uids) {
    for (const uid of uids) state.detailCache.delete(detailCacheKey(folder, uid));
  }

  async function openMessage(folder, uid, remoteImages = false) {
    if (folder === state.currentFolder) {
      state.focusedUid = uid;
      if (state.selectionAnchorUid === null || state.selectedUids.size === 0) {
        state.selectionAnchorUid = uid;
      }
    }
    if (state.detailAbort) {
      state.detailAbort.abort();
      state.detailAbort = null;
    }
    const controller = new AbortController();
    state.detailAbort = controller;
    const reqSeq = ++state.detailReqSeq;

    try {
      const listItem = state.messages.find((m) => m.uid === uid && m.folder === folder);
      const autoAllow = !remoteImages && listItem && isTrustedImageSender(listItem.fromAddress);
      const wantRemote = remoteImages || autoAllow;

      // Instant 0 ms cache hit if already fetched in this session (and remote-image requirement satisfied)
      const cached = state.detailCache.get(detailCacheKey(folder, uid));
      if (cached && (!wantRemote || cached.remoteImagesLoaded || !cached.hasRemoteImages) && (!listItem || listItem.isSeen)) {
        state.activeMessage = cached;
        renderMessageList();
        renderReader(cached);
        document.querySelector('.workspace').classList.add('reading');
        return;
      }

      const qs = new URLSearchParams({
        folder,
        uid: String(uid),
        remoteImages: String(wantRemote),
        markSeen: 'true'
      });
      let detail = await api(`/api/messages/detail?${qs.toString()}`, { signal: controller.signal });
      if (reqSeq !== state.detailReqSeq) return;

      // Fallback if message wasn't in list cache and sender is trusted
      if (!wantRemote && detail.hasRemoteImages && !detail.remoteImagesLoaded && isTrustedImageSender(detail.fromAddress)) {
        const qs2 = new URLSearchParams({
          folder,
          uid: String(uid),
          remoteImages: 'true',
          markSeen: 'false'
        });
        detail = await api(`/api/messages/detail?${qs2.toString()}`, { signal: controller.signal });
        if (reqSeq !== state.detailReqSeq) return;
      }

      cacheMessageDetail(detail);
      state.activeMessage = detail;

      if (listItem && !listItem.isSeen) {
        listItem.isSeen = true;
        const fObj = state.folders.find((f) => f.fullName === folder);
        if (fObj && fObj.unreadCount > 0) {
          fObj.unreadCount--;
          renderFolders();
          updateTabTitle();
        }
      }
      renderMessageList();
      renderReader(detail);
      document.querySelector('.workspace').classList.add('reading');
    } catch (e) {
      if (e.name === 'AbortError' || reqSeq !== state.detailReqSeq) return;
      showToast(e.message);
    } finally {
      if (state.detailAbort === controller) state.detailAbort = null;
    }
  }

  function updateForwardButtons(d) {
    const attCount = (d && Array.isArray(d.attachments)) ? d.attachments.length : 0;
    const btnFwd = $('btnForward');
    const lblFwd = $('btnForwardLbl');
    const btnCaret = $('btnForwardMenu');
    const splitGroup = $('forwardSplitGroup');
    const withAttMenuLbl = $('forwardWithAttMenuLbl');
    if (lblFwd) {
      lblFwd.textContent = attCount > 0 ? `${t('forward')} (${attCount})` : t('forward');
    }
    if (btnFwd) {
      btnFwd.title = attCount > 0 ? t('forwardWithAtt') : t('forward');
    }
    if (btnCaret) {
      btnCaret.classList.toggle('hidden', attCount === 0);
    }
    if (splitGroup) {
      splitGroup.classList.toggle('has-caret', attCount > 0);
    }
    if (withAttMenuLbl) {
      withAttMenuLbl.textContent = attCount > 0 ? `${t('forwardWithAtt')} (${attCount})` : t('forwardWithAtt');
    }
  }

  function updateReaderStarBtn(isFlagged) {
    const btn = $('btnReaderStar');
    if (!btn) return;
    btn.classList.toggle('is-flagged', !!isFlagged);
    const label = isFlagged ? t('unstar') : t('star');
    btn.title = label;
    btn.setAttribute('aria-label', label);
  }

  function renderReader(d) {
    closeReaderPopovers();
    $('readerEmpty').classList.add('hidden');
    $('readerContent').classList.remove('hidden');

    const activeF = state.folders.find((f) => f.fullName === d.folder);
    const isDrafts = activeF && activeF.role === 'drafts';
    $('btnEditDraft').classList.toggle('hidden', !isDrafts);
    updateForwardButtons(d);

    $('readerSubject').textContent = d.subject || t('noSubject');
    const initials = (d.fromName || d.fromAddress || '?').trim().slice(0, 2).toUpperCase();
    $('readerAvatar').textContent = initials;
    $('readerFrom').textContent = d.fromName ? `${d.fromName} <${d.fromAddress}>` : d.fromAddress;
    $('readerTo').textContent = `${t('to')}: ${d.to.map((a) => (a.name ? `${a.name} <${a.address}>` : a.address)).join(', ')}`;

    if (d.cc && d.cc.length > 0) {
      $('readerCc').textContent = `CC: ${d.cc.map((a) => (a.name ? `${a.name} <${a.address}>` : a.address)).join(', ')}`;
      $('readerCc').classList.remove('hidden');
    } else {
      $('readerCc').classList.add('hidden');
    }

    $('readerDate').textContent = `${fmtDateFull(d.dateUtc)} · ${fmtBytes(d.sizeBytes)}`;
    updateReaderStarBtn(d.isFlagged);
    $('remoteImagesBar').classList.toggle('hidden', !(d.hasRemoteImages && !d.remoteImagesLoaded));

    // Protected Blob attachment downloads (zero token in URL)
    const attBar = $('attachmentsBar');
    attBar.innerHTML = '';
    if (d.attachments && d.attachments.length > 0) {
      attBar.classList.remove('hidden');
      for (const a of d.attachments) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'att-chip';
        btn.style.cursor = 'pointer';
        const ico = document.createElement('span');
        ico.setAttribute('aria-hidden', 'true');
        ico.innerHTML = '<svg viewBox="0 0 24 24" width="13" height="13" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/></svg>';
        const txt = document.createElement('span');
        txt.textContent = `${a.fileName}${a.sizeBytes > 0 ? ` (${fmtBytes(a.sizeBytes)})` : ''}`;
        btn.append(ico, txt);
        const url = `/api/messages/attachment?folder=${encodeURIComponent(d.folder)}&uid=${d.uid}&index=${a.index}`;
        btn.addEventListener('click', () => downloadProtectedFile(url, a.fileName, btn));
        attBar.appendChild(btn);
      }
      if (d.attachments.length > 1) {
        const zipBtn = document.createElement('button');
        zipBtn.type = 'button';
        zipBtn.className = 'att-chip';
        zipBtn.style.cursor = 'pointer';
        zipBtn.textContent = t('allZip');
        const zipUrl = `/api/messages/attachments.zip?folder=${encodeURIComponent(d.folder)}&uid=${d.uid}`;
        zipBtn.addEventListener('click', () => downloadProtectedFile(zipUrl, `attachments-${d.uid}.zip`, zipBtn));
        attBar.appendChild(zipBtn);
      }
    } else {
      attBar.classList.add('hidden');
    }

    const rawBodyHtml = d.htmlBody || '';
    const hasVisibleContent = Boolean(rawBodyHtml.replace(/<[^>]*>/g, '').trim()) || /<img\b/i.test(rawBodyHtml);
    const bodyMarkup = hasVisibleContent
      ? rawBodyHtml
      : (d.attachments && d.attachments.length > 0
        ? `<div style="padding:18px 20px;border:1px dashed #cbd5e1;border-radius:10px;background:#f8fafc;color:#475569;font-size:13.5px;">${escapeHtml(t('attachmentOnlyHint'))}</div>`
        : '');

    function showReaderShadowFallback(markup) {
      const fb = $('readerBodyFallback');
      const fr = $('readerFrame');
      if (!fb) return;
      if (!fb._nxShadow) {
        fb._nxShadow = fb.attachShadow({ mode: 'closed' });
      }
      const safeMarkup = sanitizeForCompose(markup);
      fb._nxShadow.innerHTML = `<style>:host{display:block;color:#111827;background:#ffffff;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;font-size:14px;line-height:1.55;word-break:break-word;}.nx-mail-body{padding:16px 20px;}img{max-width:100%;height:auto;}a{color:#2563eb;}blockquote{border-left:3px solid #cbd5e1;margin:8px 0;padding-left:12px;color:#475569;}pre{overflow-x:auto;background:#f8fafc;padding:10px;border-radius:6px;}</style><div class="nx-mail-body">${safeMarkup}</div>`;
      if (fr) fr.classList.add('hidden');
      fb.classList.remove('hidden');
    }

    const cspImg = d.remoteImagesLoaded ? 'data: https: http:' : 'data:';
    const htmlDoc = `<!doctype html><html><head><meta charset="utf-8"><meta name="referrer" content="no-referrer"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'none'; object-src 'none'; media-src 'none'; form-action 'none'; base-uri 'none'; style-src 'unsafe-inline'; img-src ${cspImg}; font-src data:;"><style>:root{color-scheme:light;}html,body{margin:0;padding:16px 20px;overscroll-behavior:contain;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;font-size:14px;line-height:1.55;color:#111827;background:#ffffff;word-break:break-word;}img{max-width:100%;height:auto;}a{color:#2563eb;}blockquote{border-left:3px solid #cbd5e1;margin:8px 0;padding-left:12px;color:#475569;}pre{overflow-x:auto;background:#f8fafc;padding:10px;border-radius:6px;}</style></head><body>${bodyMarkup}</body></html>`;

    const fb = $('readerBodyFallback');
    if (fb) {
      fb.classList.add('hidden');
      if (fb._nxShadow) fb._nxShadow.innerHTML = '';
    }

    // Write synchronously into a fresh sandboxed about:blank iframe (avoiding Chromium's about:srcdoc + Service Worker blank race)
    // and self-verify after layout; fall back to an isolated closed Shadow DOM if any browser/extension blocks iframe painting.
    const oldFrame = $('readerFrame');
    let activeFrame = oldFrame;
    if (oldFrame && oldFrame.parentNode) {
      const fresh = document.createElement('iframe');
      fresh.id = 'readerFrame';
      fresh.className = 'reader-frame';
      fresh.setAttribute('sandbox', 'allow-same-origin allow-popups allow-popups-to-escape-sandbox');
      fresh.title = 'Message body';
      oldFrame.parentNode.replaceChild(fresh, oldFrame);
      activeFrame = fresh;
    } else if (oldFrame) {
      oldFrame.classList.remove('hidden');
    }

    let wroteOk = false;
    try {
      const doc = activeFrame?.contentDocument;
      if (doc) {
        doc.open();
        doc.write(htmlDoc);
        doc.close();
        wroteOk = true;
      }
    } catch {}

    const expectVisible = hasVisibleContent || (d.attachments && d.attachments.length > 0);
    if (!wroteOk && expectVisible) {
      showReaderShadowFallback(bodyMarkup);
    } else if (expectVisible) {
      const checkUid = d.uid;
      const checkFolder = d.folder;
      setTimeout(() => {
        if (!state.activeMessage || state.activeMessage.uid !== checkUid || state.activeMessage.folder !== checkFolder) return;
        const cur = $('readerFrame');
        let ok = false;
        try {
          const b = cur?.contentDocument?.body;
          if (b) {
            const hasTxt = Boolean((b.innerText || b.textContent || '').trim());
            const hasImg = Boolean(b.querySelector('img'));
            const rect = cur.getBoundingClientRect();
            ok = (hasTxt || hasImg) && rect.height >= 40;
          }
        } catch {}
        if (!ok) {
          showReaderShadowFallback(bodyMarkup);
        }
      }, 120);
    }
  }

  async function setFlags(uids, flags) {
    try {
      await api('/api/messages/flags', {
        method: 'POST',
        json: { folder: state.currentFolder, uids, ...flags }
      });
      invalidateCachedMessages(state.currentFolder, uids);
      for (const m of state.messages) {
        if (uids.includes(m.uid)) {
          if (flags.seen !== undefined) m.isSeen = flags.seen;
          if (flags.flagged !== undefined) m.isFlagged = flags.flagged;
        }
      }
      if (state.activeMessage && uids.includes(state.activeMessage.uid)) {
        if (flags.seen !== undefined) state.activeMessage.isSeen = flags.seen;
        if (flags.flagged !== undefined) {
          state.activeMessage.isFlagged = flags.flagged;
          updateReaderStarBtn(flags.flagged);
        }
      }
      renderMessageList();
    } catch (e) {
      showToast(e.message);
    }
  }

  async function moveMessages(uids, targetFolder) {
    if (!uids || uids.length === 0 || !targetFolder || targetFolder === state.currentFolder || state.bulkBusy) return;
    state.bulkBusy = true;
    updateBulkBar();
    try {
      await api('/api/messages/move', {
        method: 'POST',
        json: { folder: state.currentFolder, uids, targetFolder }
      });
      invalidateCachedMessages(state.currentFolder, uids);
      const movedSet = new Set(uids);
      for (const u of uids) state.selectedUids.delete(u);
      if (state.selectedUids.size === 0) {
        state.selectionAnchorUid = null;
        state.shiftBaseSelectedUids = null;
      }
      if (state.activeMessage && movedSet.has(state.activeMessage.uid)) {
        clearReader();
      }
      state.messages = state.messages.filter((m) => !movedSet.has(m.uid));
      state.totalCount = Math.max(0, state.totalCount - uids.length);
      renderMessageList();

      const targetObj = state.folders.find((f) => f.fullName === targetFolder);
      const targetName = targetObj ? folderDisplayName(targetObj) : targetFolder;
      showToast(uids.length === 1
        ? t('movedOneOk', { folder: targetName })
        : t('movedManyOk', { n: uids.length, folder: targetName }));
      scheduleRealtimeRefresh();
    } catch (e) {
      showToast(e.message);
    } finally {
      state.bulkBusy = false;
      updateBulkBar();
    }
  }

  async function deleteMessages(uids) {
    if (!uids || uids.length === 0 || state.bulkBusy) return;
    const activeF = state.folders.find((f) => f.fullName === state.currentFolder);
    const permanent = isTrashFolder(activeF);
    const count = uids.length;

    // Only confirm irreversible permanent deletion inside Trash; moving to Trash happens immediately.
    if (permanent) {
      let detail = '';
      if (count === 1) {
        const targetMsg = state.messages.find((m) => m.uid === uids[0])
          || (state.activeMessage && state.activeMessage.uid === uids[0] ? state.activeMessage : null);
        if (targetMsg) {
          detail = targetMsg.subject || t('noSubject');
        }
      }

      const ok = await showConfirmDialog({
        title: count === 1 ? t('permDeleteOneTitle') : t('permDeleteManyTitle', { n: count }),
        message: count === 1 ? t('permDeleteOneMsg') : t('permDeleteManyMsg', { n: count }),
        detail,
        hint: t('cannotUndoHint'),
        confirmLabel: t('permDeleteBtn'),
        tone: 'danger',
        icon: 'trash'
      });
      if (!ok) return;
    }

    state.bulkBusy = true;
    updateBulkBar();
    try {
      await api('/api/messages/delete', {
        method: 'POST',
        json: {
          folder: state.currentFolder,
          uids,
          permanent,
          trashFolder: state.acctPrefs?.specialFolders?.trash || null
        }
      });
      invalidateCachedMessages(state.currentFolder, uids);
      const delSet = new Set(uids);
      for (const u of uids) state.selectedUids.delete(u);
      if (state.selectedUids.size === 0) {
        state.selectionAnchorUid = null;
        state.shiftBaseSelectedUids = null;
      }
      if (state.activeMessage && delSet.has(state.activeMessage.uid)) {
        clearReader();
      }
      state.messages = state.messages.filter((m) => !delSet.has(m.uid));
      state.totalCount = Math.max(0, state.totalCount - count);
      renderMessageList();
      showToast(permanent
        ? (count === 1 ? t('deletedOneOk') : t('deletedManyOk', { n: count }))
        : (count === 1 ? t('movedToTrashOneOk') : t('movedToTrashManyOk', { n: count })));
      scheduleRealtimeRefresh();
    } catch (e) {
      showToast(e.message);
    } finally {
      state.bulkBusy = false;
      updateBulkBar();
    }
  }

  function clearReader() {
    state.activeMessage = null;
    $('readerContent').classList.add('hidden');
    $('readerEmpty').classList.remove('hidden');
    const fb = $('readerBodyFallback');
    if (fb) {
      fb.classList.add('hidden');
      if (fb._nxShadow) fb._nxShadow.innerHTML = '';
    }
    const oldFrame = $('readerFrame');
    if (oldFrame && oldFrame.parentNode) {
      const blank = document.createElement('iframe');
      blank.id = 'readerFrame';
      blank.className = 'reader-frame';
      blank.setAttribute('sandbox', 'allow-same-origin allow-popups allow-popups-to-escape-sandbox');
      blank.title = 'Message body';
      oldFrame.parentNode.replaceChild(blank, oldFrame);
    }
    document.querySelector('.workspace').classList.remove('reading');
  }

  async function renameFolder(f) {
    const nn = await showPromptDialog({
      title: t('renameFolderTitle'),
      message: t('promptRenameFolder', { name: f.name }),
      initialValue: f.name,
      confirmLabel: t('renameBtn')
    });
    if (!nn || nn.trim() === f.name) return;
    try {
      await api('/api/folders/rename', { method: 'PUT', json: { fullName: f.fullName, newName: nn.trim() } });
      scheduleRealtimeRefresh();
    } catch (e) { showToast(e.message); }
  }

  async function deleteFolder(f) {
    const ok = await showConfirmDialog({
      title: t('deleteFolderTitle'),
      message: t('confirmDeleteFolder', { name: f.name }),
      detail: f.fullName,
      hint: t('cannotUndoHint'),
      confirmLabel: t('deleteFolderBtn'),
      tone: 'danger',
      icon: 'warning'
    });
    if (!ok) return;
    try {
      await api('/api/folders/delete', { method: 'POST', json: { fullName: f.fullName } });
      if (state.currentFolder === f.fullName) state.currentFolder = 'INBOX';
      showToast(t('folderDeletedOk', { name: f.name }));
      scheduleRealtimeRefresh();
    } catch (e) { showToast(e.message); }
  }

  // Defense-in-depth DOM sanitizer before placing untrusted email HTML into same-origin contenteditable
  function sanitizeForCompose(rawHtml, { stripColors = false } = {}) {
    if (!rawHtml) return '';
    try {
      const doc = new DOMParser().parseFromString(String(rawHtml), 'text/html');
      doc.querySelectorAll('script,style,iframe,frame,frameset,object,embed,applet,form,input,button,select,textarea,base,meta,link,svg,math').forEach((el) => el.remove());
      doc.querySelectorAll('*').forEach((el) => {
        for (const attr of Array.from(el.attributes)) {
          const name = attr.name.toLowerCase();
          const val = (attr.value || '').trim();
          if (name.startsWith('on') || name === 'srcdoc') {
            el.removeAttribute(attr.name);
            continue;
          }
          if (stripColors && (name === 'color' || name === 'bgcolor')) {
            el.removeAttribute(attr.name);
            continue;
          }
          if ((name === 'href' || name === 'src' || name === 'action') && /^\s*(javascript|vbscript):/i.test(val)) {
            el.removeAttribute(attr.name);
            continue;
          }
          if (name === 'style') {
            let cleaned = val
              .replace(/\b(position|z-index|top|left|right|bottom|behavior|-moz-binding)\s*:[^;]+;?/gi, '')
              .replace(/expression\s*\(/gi, '');
            if (stripColors) {
              cleaned = cleaned.replace(/(^|;)\s*(color|background(?:-color)?)\s*:[^;]+;?/gi, '$1');
            }
            if (cleaned.trim()) el.setAttribute('style', cleaned);
            else el.removeAttribute('style');
          }
        }
      });
      return doc.body.innerHTML;
    } catch {
      return escapeHtml(rawHtml);
    }
  }

  // Compose / Reply / Forward / Draft + 10s Autosave
  const COMPOSE_AUTOSAVE_MS = 10000;

  function getComposeSnapshot() {
    const srcPart = state.composeSourceAtts.map((a) => a.index).join(',');
    const filePart = state.composeFiles.map((f) => `${f.name}:${f.size}:${f.lastModified}`).join('|');
    return [
      $('cmpTo').value.trim(),
      $('cmpCc').value.trim(),
      $('cmpBcc').value.trim(),
      $('cmpSubject').value,
      $('cmpEditor').innerHTML,
      srcPart,
      filePart
    ].join('\u0000');
  }

  function hasComposeUserContent() {
    return Boolean(
      $('cmpTo').value.trim()
      || $('cmpCc').value.trim()
      || $('cmpBcc').value.trim()
      || $('cmpSubject').value.trim()
      || ($('cmpEditor').innerText || '').trim()
      || state.composeFiles.length > 0
      || state.composeSourceAtts.length > 0
    );
  }

  function setComposeDraftStatus(kind, text) {
    const el = $('composeDraftStatus');
    if (!el) return;
    el.className = 'draft-status' + (kind ? ` ${kind}` : '');
    el.textContent = text || '';
  }

  function markComposeDirty() {
    if ($('composeModal').classList.contains('hidden')) return;
    if (getComposeSnapshot() === state.composeSavedSnapshot) return;
    if (!navigator.onLine || state.liveState === 'offline') {
      state.composePendingAutosave = true;
      setComposeDraftStatus('is-warn', t('draftOfflinePending'));
    } else if (!state.composeBusy) {
      setComposeDraftStatus('', t('draftUnsaved'));
    }
  }

  function stopComposeAutosave() {
    clearInterval(state.composeAutosaveTimer);
    state.composeAutosaveTimer = null;
    state.composePendingAutosave = false;
  }

  function startComposeAutosave() {
    stopComposeAutosave();
    state.composeAutosaveTimer = setInterval(() => {
      runComposeAutosave();
    }, COMPOSE_AUTOSAVE_MS);
  }

  function closeComposeModal() {
    stopComposeAutosave();
    $('composeModal').classList.add('hidden');
    setComposeDraftStatus('', '');
    state.connModalDismissedForCompose = false;
    renderConnectionModal();
  }

  function runComposeAutosave() {
    if ($('composeModal').classList.contains('hidden') || !state.session) {
      stopComposeAutosave();
      return;
    }
    if (state.composeBusy) return;
    const snap = getComposeSnapshot();
    if (snap === state.composeSavedSnapshot || !hasComposeUserContent()) return;
    if (!navigator.onLine || state.liveState === 'offline') {
      state.composePendingAutosave = true;
      setComposeDraftStatus('is-warn', t('draftOfflinePending'));
      return;
    }
    const p = submitCompose(true, { silent: true });
    state.composeAutosavePromise = p;
    p.finally(() => {
      if (state.composeAutosavePromise === p) state.composeAutosavePromise = null;
    });
  }

  async function discardComposeDraft() {
    if (state.composeAutosavePromise) {
      try { await state.composeAutosavePromise; } catch {}
    }
    const draftUid = state.composeCtx.draftUid;
    const draftFolder = state.composeCtx.draftFolder || state.acctPrefs?.specialFolders?.drafts || state.folders.find((f) => f.role === 'drafts')?.fullName || 'Drafts';
    closeComposeModal();
    if (draftUid && state.session) {
      try {
        await api('/api/messages/delete', {
          method: 'POST',
          json: { folder: draftFolder, uids: [draftUid], permanent: true }
        });
        invalidateCachedMessages(draftFolder, [draftUid]);
        showToast(t('draftDiscarded'));
        scheduleRealtimeRefresh();
      } catch {}
    }
  }

  function openCompose(mode = 'new', detail = null, opts = {}) {
    state.composeFiles = [];
    state.composeSourceAtts = [];
    state.composeAllSourceAtts = [];
    state.composeCtx = { inReplyTo: '', replyFolder: '', replyUid: null, draftUid: null, draftFolder: '', sourceFolder: '', sourceUid: null };
    state.composePendingAutosave = false;
    $('cmpTo').value = '';
    $('cmpCc').value = '';
    $('cmpBcc').value = '';
    $('cmpSubject').value = '';
    $('cmpCcRow').classList.add('hidden');
    $('cmpBccRow').classList.add('hidden');

    const sig = state.acctPrefs.signature || '';
    const sigHtml = sig
      ? `<br><br><div>--<br>${escapeHtml(sig).replace(/\n/g, '<br>')}</div>`
      : '';

    if (mode === 'new') {
      $('composeTitle').textContent = t('compose');
      $('cmpEditor').innerHTML = sigHtml ? `<br>${sigHtml}` : '';
    } else if (detail && (mode === 'reply' || mode === 'replyAll')) {
      $('composeTitle').textContent = mode === 'replyAll' ? t('replyAll') : t('reply');
      const replyTarget = (detail.replyTo && detail.replyTo.length > 0 ? detail.replyTo[0].address : detail.fromAddress) || '';
      $('cmpTo').value = replyTarget;
      if (mode === 'replyAll') {
        const myEmail = (state.session?.email || '').toLowerCase();
        const ccList = [...(detail.to || []), ...(detail.cc || [])]
          .map((a) => a.address)
          .filter((a) => a && a.toLowerCase() !== myEmail && a.toLowerCase() !== replyTarget.toLowerCase());
        if (ccList.length > 0) {
          $('cmpCc').value = Array.from(new Set(ccList)).join(', ');
          $('cmpCcRow').classList.remove('hidden');
        }
      }
      const sub = detail.subject || '';
      $('cmpSubject').value = /^re:/i.test(sub) ? sub : `Re: ${sub}`;
      state.composeCtx = { inReplyTo: detail.messageId || '', replyFolder: detail.folder, replyUid: detail.uid, draftUid: null, draftFolder: '', sourceFolder: '', sourceUid: null };
      const quoteHead = `${fmtDateFull(detail.dateUtc)}, ${escapeHtml(detail.fromName || detail.fromAddress)}:`;
      $('cmpEditor').innerHTML = `<br>${sigHtml}<br><div class="nx-quote-head" style="color:#64748b;font-size:12px;">${quoteHead}</div><blockquote style="border-left:3px solid #cbd5e1;margin:6px 0;padding-left:10px;">${sanitizeForCompose(detail.htmlBody || '')}</blockquote>`;
    } else if (detail && mode === 'forward') {
      const includeAtts = opts.includeAttachments !== false;
      const srcAtts = Array.isArray(detail.attachments) ? detail.attachments.map((a) => ({ ...a })) : [];
      state.composeAllSourceAtts = srcAtts;
      state.composeSourceAtts = includeAtts ? srcAtts.map((a) => ({ ...a })) : [];
      state.composeCtx = { inReplyTo: '', replyFolder: '', replyUid: null, draftUid: null, draftFolder: '', sourceFolder: detail.folder, sourceUid: detail.uid };

      $('composeTitle').textContent = srcAtts.length > 0
        ? (includeAtts ? t('forwardWithAtt') : t('forwardNoAttTitle'))
        : t('forward');
      const sub = detail.subject || '';
      $('cmpSubject').value = /^fwd?:/i.test(sub) ? sub : `Fwd: ${sub}`;
      const toLine = detail.to && detail.to.length > 0
        ? `<br>To: ${escapeHtml(detail.to.map((a) => (a.name ? `${a.name} <${a.address}>` : a.address)).join(', '))}`
        : '';
      const fromLine = detail.fromName ? `${detail.fromName} <${detail.fromAddress}>` : (detail.fromAddress || '');
      const fwdHead = `---------- Forwarded message ----------<br>From: ${escapeHtml(fromLine)}<br>Date: ${escapeHtml(fmtDateFull(detail.dateUtc))}<br>Subject: ${escapeHtml(sub)}${toLine}`;
      $('cmpEditor').innerHTML = `<br>${sigHtml}<br><div class="nx-quote-head" style="color:#64748b;font-size:12px;">${fwdHead}</div><br><div class="nx-fwd-body">${sanitizeForCompose(detail.htmlBody || '')}</div>`;
    } else if (detail && mode === 'draft') {
      const srcAtts = Array.isArray(detail.attachments) ? detail.attachments.map((a) => ({ ...a })) : [];
      state.composeAllSourceAtts = srcAtts;
      state.composeSourceAtts = srcAtts.map((a) => ({ ...a }));
      $('composeTitle').textContent = t('editDraft');
      $('cmpTo').value = (detail.to || []).map((a) => a.address).join(', ');
      if (detail.cc && detail.cc.length > 0) {
        $('cmpCc').value = detail.cc.map((a) => a.address).join(', ');
        $('cmpCcRow').classList.remove('hidden');
      }
      $('cmpSubject').value = detail.subject || '';
      $('cmpEditor').innerHTML = sanitizeForCompose(detail.htmlBody || '');
      state.composeCtx = { inReplyTo: '', replyFolder: '', replyUid: null, draftUid: detail.uid, draftFolder: detail.folder, sourceFolder: detail.folder, sourceUid: detail.uid };
    }

    renderComposeAttachments();
    state.composeSavedSnapshot = getComposeSnapshot();
    setComposeDraftStatus('', '');
    renderConnectionBanner();
    $('composeModal').classList.remove('hidden');
    startComposeAutosave();
    if ($('cmpTo').value) $('cmpEditor').focus();
    else $('cmpTo').focus();
  }

  function renderComposeAttachments() {
    const wrap = $('cmpAttachments');
    wrap.innerHTML = '';

    const restoreBtn = $('btnRestoreSrcAtts');
    const missingOrig = state.composeAllSourceAtts.length - state.composeSourceAtts.length;
    if (restoreBtn) {
      if (missingOrig > 0) {
        restoreBtn.textContent = t('restoreSourceAtts', { n: state.composeAllSourceAtts.length });
        restoreBtn.classList.remove('hidden');
      } else {
        restoreBtn.classList.add('hidden');
      }
    }

    const totalCount = state.composeSourceAtts.length + state.composeFiles.length;
    if (totalCount === 0) {
      wrap.classList.add('hidden');
      return;
    }
    wrap.classList.remove('hidden');

    state.composeSourceAtts.forEach((att, idx) => {
      const chip = document.createElement('span');
      chip.className = 'cmp-att-chip is-source';
      const tag = document.createElement('span');
      tag.className = 'cmp-att-tag';
      tag.textContent = t('origAttTag');
      const lbl = document.createElement('span');
      lbl.textContent = `${att.fileName}${att.sizeBytes > 0 ? ` (${fmtBytes(att.sizeBytes)})` : ''}`;
      const del = document.createElement('button');
      del.type = 'button';
      del.className = 'cmp-att-del';
      del.textContent = '×';
      del.addEventListener('click', () => {
        state.composeSourceAtts.splice(idx, 1);
        renderComposeAttachments();
        markComposeDirty();
      });
      chip.append(tag, lbl, del);
      wrap.appendChild(chip);
    });

    state.composeFiles.forEach((file, idx) => {
      const chip = document.createElement('span');
      chip.className = 'cmp-att-chip';
      const lbl = document.createElement('span');
      lbl.textContent = `${file.name} (${fmtBytes(file.size)})`;
      const del = document.createElement('button');
      del.type = 'button';
      del.className = 'cmp-att-del';
      del.textContent = '×';
      del.addEventListener('click', () => {
        state.composeFiles.splice(idx, 1);
        renderComposeAttachments();
        markComposeDirty();
      });
      chip.append(lbl, del);
      wrap.appendChild(chip);
    });

    if (totalCount >= 2 || state.composeSourceAtts.length >= 1) {
      const clearBtn = document.createElement('button');
      clearBtn.type = 'button';
      clearBtn.className = 'cmp-att-clear';
      clearBtn.textContent = t('removeAllAtts');
      clearBtn.addEventListener('click', () => {
        state.composeSourceAtts = [];
        state.composeFiles = [];
        renderComposeAttachments();
        markComposeDirty();
      });
      wrap.appendChild(clearBtn);
    }
  }

  function addComposeFiles(fileList) {
    const maxBytes = (state.session?.maxAttachmentMb || 25) * 1024 * 1024;
    let total = state.composeFiles.reduce((s, f) => s + f.size, 0)
      + state.composeSourceAtts.reduce((s, a) => s + (a.sizeBytes || 0), 0);
    for (const f of fileList) {
      if (total + f.size > maxBytes) {
        showToast(`Max ${state.session?.maxAttachmentMb || 25} MB`);
        break;
      }
      total += f.size;
      state.composeFiles.push(f);
    }
    renderComposeAttachments();
    markComposeDirty();
  }

  async function submitCompose(isDraft, { silent = false } = {}) {
    if (!silent && state.composeAutosavePromise) {
      try { await state.composeAutosavePromise; } catch {}
    }
    if (state.composeBusy) return;

    const btn = isDraft ? $('btnSaveDraft') : $('btnSendMail');
    const origText = btn.textContent;
    const snapshotBeforeSave = getComposeSnapshot();
    const oldDraftUid = state.composeCtx.draftUid;

    state.composeBusy = true;
    if (silent) {
      setComposeDraftStatus('is-saving', t('draftAutosaving'));
    } else {
      btn.disabled = true;
      if (!isDraft) btn.textContent = t('sending');
    }

    try {
      const fd = new FormData();
      fd.append('to', $('cmpTo').value.trim());
      fd.append('cc', $('cmpCc').value.trim());
      fd.append('bcc', $('cmpBcc').value.trim());
      fd.append('subject', $('cmpSubject').value);
      fd.append('htmlBody', $('cmpEditor').innerHTML);
      fd.append('textBody', $('cmpEditor').innerText);
      fd.append('displayName', state.acctPrefs.displayName || '');
      fd.append('isDraft', String(isDraft));
      if (state.acctPrefs?.specialFolders?.sent) fd.append('sentFolder', state.acctPrefs.specialFolders.sent);
      if (state.acctPrefs?.specialFolders?.drafts) fd.append('draftsFolder', state.acctPrefs.specialFolders.drafts);
      if (state.composeCtx.inReplyTo) fd.append('inReplyTo', state.composeCtx.inReplyTo);
      if (state.composeCtx.replyFolder) fd.append('replyFolder', state.composeCtx.replyFolder);
      if (state.composeCtx.replyUid) fd.append('replyUid', String(state.composeCtx.replyUid));
      if (state.composeCtx.draftUid) fd.append('draftUid', String(state.composeCtx.draftUid));
      if (state.composeCtx.sourceFolder && state.composeCtx.sourceUid && state.composeSourceAtts.length > 0) {
        fd.append('sourceFolder', state.composeCtx.sourceFolder);
        fd.append('sourceUid', String(state.composeCtx.sourceUid));
        fd.append('sourceAttachmentIndices', state.composeSourceAtts.map((a) => a.index).join(','));
      }
      for (const f of state.composeFiles) fd.append('files', f, f.name);

      const res = await api('/api/messages/send', { method: 'POST', body: fd });
      if (isDraft) {
        state.composeSavedSnapshot = snapshotBeforeSave;
        state.composePendingAutosave = false;
        if (res?.savedUid) {
          const savedFolder = res.savedFolder || state.composeCtx.draftFolder || state.acctPrefs?.specialFolders?.drafts || 'Drafts';
          if (oldDraftUid) invalidateCachedMessages(savedFolder, [oldDraftUid]);
          state.composeCtx.draftUid = res.savedUid;
          state.composeCtx.draftFolder = savedFolder;
          if (state.composeCtx.sourceUid && oldDraftUid && state.composeCtx.sourceUid === oldDraftUid) {
            state.composeCtx.sourceUid = res.savedUid;
            state.composeCtx.sourceFolder = savedFolder;
            state.composeSourceAtts.forEach((a, i) => { a.index = i; });
            state.composeAllSourceAtts = state.composeSourceAtts.map((a) => ({ ...a }));
          }
        }
        if (silent) {
          if (!$('composeModal').classList.contains('hidden')) {
            const loc = currentLang() === 'de' ? 'de-DE' : 'en-US';
            const timeStr = getDateFmt('time', loc, { hour: '2-digit', minute: '2-digit' }).format(new Date());
            setComposeDraftStatus('is-saved', t('draftAutoSavedAt', { time: timeStr }));
          }
          const viewingDrafts = state.composeCtx.draftFolder
            && state.composeCtx.draftFolder.toLowerCase() === state.currentFolder.toLowerCase();
          scheduleRealtimeRefresh(Boolean(viewingDrafts));
        } else {
          closeComposeModal();
          showToast(res.warning || t('draftSaved'));
          scheduleRealtimeRefresh();
        }
      } else {
        closeComposeModal();
        showToast(res.warning || t('sentOk'));
        scheduleRealtimeRefresh();
      }
    } catch (e) {
      if (silent) {
        state.composePendingAutosave = true;
        const offline = !navigator.onLine || state.liveState === 'offline';
        setComposeDraftStatus(offline ? 'is-warn' : 'is-error', offline ? t('draftOfflinePending') : t('draftAutosaveFailed'));
      } else {
        showToast(e.message);
      }
    } finally {
      state.composeBusy = false;
      if (!silent) {
        btn.disabled = false;
        btn.textContent = origText;
      }
    }
  }

  function escapeHtml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function closeMobileSidebar() {
    $('sidebar').classList.remove('open');
    $('sidebarBackdrop').classList.add('hidden');
  }

  function bindEvents() {
    $('btnLoginLang').addEventListener('click', () => {
      state.prefs.lang = currentLang() === 'de' ? 'en' : 'de';
      savePrefs();
      applyI18n();
    });
    $('btnLoginTheme').addEventListener('click', () => {
      const dark = document.documentElement.dataset.theme === 'dark';
      state.prefs.theme = dark ? 'light' : 'dark';
      savePrefs();
      applyTheme();
    });

    $('btnCancelAddAccount').addEventListener('click', () => cancelAddAccount());

    $('loginForm').addEventListener('submit', async (ev) => {
      ev.preventDefault();
      const errEl = $('loginError');
      errEl.classList.add('hidden');
      const btn = $('btnLogin');
      btn.disabled = true;
      btn.textContent = t('signingIn');
      try {
        const wasAdding = state.addingAccount || state.accounts.length > 0;
        if (state.token && state.session) {
          updateAccountMeta(state.token, { lastFolder: state.currentFolder });
        }
        const payload = {
          email: $('loginEmail').value.trim(),
          password: $('loginPassword').value
        };
        if (state.config?.enableCustomServerInput && $('customImapHost').value.trim()) {
          payload.customImapHost = $('customImapHost').value.trim();
          payload.customImapPort = parseInt($('customImapPort').value, 10) || 993;
          payload.customSmtpHost = $('customSmtpHost').value.trim() || payload.customImapHost;
          payload.customSmtpPort = parseInt($('customSmtpPort').value, 10) || 587;
        }
        // skipAuth: true so logging into a second account never revokes existing accounts' server sessions
        const res = await api('/api/auth/login', { method: 'POST', json: payload, skipAuth: true });
        const oldDupToken = upsertAccount(res.email, res.token, { lastFolder: 'INBOX' });
        if (oldDupToken) revokeTokenOnServer(oldDupToken);

        state.activeMessage = null;
        state.selectedUids.clear();
        state.detailCache.clear();
        state.folders = [];
        state.messages = [];
        state.query = '';
        state.searchScope = 'headers';
        state.filter = 'all';
        state.page = 1;
        state.currentFolder = 'INBOX';
        $('searchInput').value = '';
        $('btnClearSearch').classList.add('hidden');
        updateSearchStatusBar();
        clearReader();

        saveTabToken(res.token);
        await enterWorkspace(res);
        if (wasAdding && state.accounts.length > 1) {
          showToast(t('accountAddedOk', { email: res.email }));
        }
      } catch (e) {
        errEl.textContent = e.message;
        errEl.classList.remove('hidden');
      } finally {
        btn.disabled = false;
        btn.textContent = t('signInBtn');
      }
    });

    $('btnAccountSwitcher').addEventListener('click', (ev) => {
      ev.stopPropagation();
      const menu = $('accountMenu');
      if (menu.classList.contains('hidden')) openAccountMenu();
      else closeAccountMenu();
    });

    $('btnSidebarAccountSwitch').addEventListener('click', (ev) => {
      ev.stopPropagation();
      closeMobileSidebar();
      openAccountMenu();
    });

    $('accountBackdrop').addEventListener('click', () => closeAccountMenu());

    $('btnMobileSearch').addEventListener('click', () => openSearchModal());
    $('btnMobileCompose').addEventListener('click', () => { closeMobileSidebar(); closeAccountMenu(); openCompose('new'); });
    $('btnCloseSearchModal').addEventListener('click', () => closeSearchModal());
    $('searchModal').addEventListener('click', (ev) => {
      if (ev.target === $('searchModal')) closeSearchModal();
    });
    $('mobileSearchForm').addEventListener('submit', (ev) => {
      ev.preventDefault();
      submitMobileSearch();
    });
    $('mobileSearchInput').addEventListener('input', () => {
      $('btnClearMobileSearchInput').classList.toggle('hidden', !$('mobileSearchInput').value.trim());
    });
    $('btnClearMobileSearchInput').addEventListener('click', () => {
      $('mobileSearchInput').value = '';
      $('btnClearMobileSearchInput').classList.add('hidden');
      $('mobileSearchInput').focus();
    });
    $('btnScopeHeaders').addEventListener('click', () => setModalSearchScope('headers'));
    $('btnScopeFull').addEventListener('click', () => setModalSearchScope('full'));
    $('btnClearRecentSearches').addEventListener('click', () => clearRecentSearches());
    $('btnResetMobileSearch').addEventListener('click', () => { closeSearchModal(); clearSearch(); });
    $('searchStatusText').addEventListener('click', () => {
      if (window.innerWidth <= 768) openSearchModal();
    });

    $('btnReaderMore').addEventListener('click', (ev) => {
      ev.stopPropagation();
      if (window.innerWidth <= 768) {
        openReaderActionsSheet();
      } else {
        toggleReaderPopover('readerMoreMenu', 'btnReaderMore');
      }
    });
    $('btnCloseReaderActions').addEventListener('click', () => closeReaderActionsSheet());
    $('readerActionsModal').addEventListener('click', (ev) => {
      if (ev.target === $('readerActionsModal')) closeReaderActionsSheet();
    });
    $('readerActionsMain').addEventListener('click', (ev) => {
      const btn = ev.target.closest('button[data-act]');
      if (!btn || !state.activeMessage) return;
      const act = btn.dataset.act;
      if (act === 'movePicker') {
        closeReaderActionsSheet();
        if (state.activeMessage) openMoveFolderModal([state.activeMessage.uid]);
        return;
      }
      closeReaderActionsSheet();
      if (act === 'replyAll') openCompose('replyAll', state.activeMessage);
      else if (act === 'forward') openCompose('forward', state.activeMessage, { includeAttachments: true });
      else if (act === 'forwardNoAtt') openCompose('forward', state.activeMessage, { includeAttachments: false });
      else if (act === 'unread') setFlags([state.activeMessage.uid], { seen: false });
      else if (act === 'star') setFlags([state.activeMessage.uid], { flagged: !state.activeMessage.isFlagged });
      else if (act === 'headers') $('btnReaderHeaders').click();
      else if (act === 'eml') $('btnReaderEml').click();
      else if (act === 'print') $('btnReaderPrint').click();
    });

    $('settingsModal').addEventListener('click', (ev) => {
      if (ev.target === $('settingsModal')) $('settingsModal').classList.add('hidden');
    });
    $('headersModal').addEventListener('click', (ev) => {
      if (ev.target === $('headersModal')) $('headersModal').classList.add('hidden');
    });

    // Keep iOS visual viewport height synced when virtual keyboard opens/closes
    if (window.visualViewport) {
      const syncVisualViewport = () => {
        const h = Math.round(window.visualViewport.height);
        if (h > 200) document.documentElement.style.setProperty('--vvh', `${h}px`);
        if (window.scrollY !== 0) window.scrollTo(0, 0);
      };
      window.visualViewport.addEventListener('resize', syncVisualViewport);
      window.visualViewport.addEventListener('scroll', syncVisualViewport);
      syncVisualViewport();
    }

    document.addEventListener('click', (ev) => {
      if (!$('accountMenu').classList.contains('hidden') && !ev.target.closest('#accountSwitcherWrap')) {
        closeAccountMenu();
      }
      if (!ev.target.closest('.rt-popover-wrap')) {
        closeReaderPopovers();
      }
      if (!$('msgContextMenu').classList.contains('hidden') && !ev.target.closest('#msgContextMenu')) {
        closeMsgContextMenu();
      }
    });
    $('messageList').addEventListener('scroll', () => closeMsgContextMenu(), { passive: true });
    $('msgContextMenu').addEventListener('click', (ev) => {
      const btn = ev.target.closest('button[data-ctx]');
      if (!btn) return;
      const uids = state.ctxMenuUids.slice();
      const act = btn.dataset.ctx;
      closeMsgContextMenu();
      if (uids.length === 0) return;
      if (act === 'move') openMoveFolderModal(uids);
      else if (act === 'read') setFlags(uids, { seen: true });
      else if (act === 'unread') setFlags(uids, { seen: false });
      else if (act === 'star') {
        const vis = state.messages.filter((m) => uids.includes(m.uid));
        const allFlagged = vis.length > 0 && vis.every((m) => m.isFlagged);
        setFlags(uids, { flagged: !allFlagged });
      } else if (act === 'delete') deleteMessages(uids);
    });
    window.addEventListener('blur', () => {
      closeReaderPopovers();
      closeAccountMenu();
      closeMsgContextMenu();
    });

    $('btnAddAccount').addEventListener('click', () => {
      showLogin({ addMode: true });
    });

    $('btnNewTabAccount').addEventListener('click', () => {
      closeAccountMenu();
      window.open(window.location.origin + '/?addAccount=1', '_blank', 'noopener');
    });

    $('btnLogoutAll').addEventListener('click', () => logoutAllAccounts());
    $('btnLogout').addEventListener('click', () => logoutAccount());

    $('btnInstallPwa').addEventListener('click', async () => {
      const promptEv = state.deferredInstallPrompt;
      if (!promptEv) return;
      state.deferredInstallPrompt = null;
      try {
        await promptEv.prompt();
        await promptEv.userChoice;
      } catch {}
      updatePwaInstallUi();
    });

    window.addEventListener('beforeinstallprompt', (ev) => {
      ev.preventDefault();
      state.deferredInstallPrompt = ev;
      updatePwaInstallUi();
    });

    window.addEventListener('appinstalled', () => {
      state.deferredInstallPrompt = null;
      updatePwaInstallUi();
    });

    document.addEventListener('visibilitychange', () => {
      if (!document.hidden && state.session) {
        pingBackgroundAccounts();
        if (state.hub && state.hub.state === 'Disconnected') {
          startSignalR();
        }
      }
    });

    // Prevent iOS Safari / PWA rubber-band overscroll both on chrome and at top/bottom scroll boundaries
    const SCROLLABLE_ZONE_SEL = '.message-list, .folder-list, .modal-body, .sheet-body, .rt-menu-scroll, .compose-editor, .set-folders-wrap, .headers-pre, .login-shell, .reader-toolbar, .account-menu-list, .attachments-bar';
    const INTERACTIVE_EDIT_SEL = 'input, textarea, select, [contenteditable="true"]';
    let touchStartY = 0;
    let touchStartX = 0;
    document.addEventListener('touchstart', (ev) => {
      if (ev.touches && ev.touches.length === 1) {
        touchStartY = ev.touches[0].clientY;
        touchStartX = ev.touches[0].clientX;
      }
    }, { passive: true });
    document.addEventListener('touchmove', (ev) => {
      if (!ev.touches || ev.touches.length !== 1) return;
      if (ev.target && ev.target.closest && ev.target.closest(INTERACTIVE_EDIT_SEL)) return;
      const dy = ev.touches[0].clientY - touchStartY;
      const dx = ev.touches[0].clientX - touchStartX;
      const isHoriz = Math.abs(dx) > Math.abs(dy);
      let el = ev.target;
      let canMove = false;
      while (el && el !== document.body && el !== document.documentElement) {
        if (el.matches && el.matches(SCROLLABLE_ZONE_SEL)) {
          if (isHoriz && el.scrollWidth > el.clientWidth + 1) {
            if ((dx > 0 && el.scrollLeft > 0) || (dx < 0 && el.scrollLeft + el.clientWidth < el.scrollWidth - 1)) {
              canMove = true;
              break;
            }
          } else if (!isHoriz && el.scrollHeight > el.clientHeight + 1) {
            if ((dy > 0 && el.scrollTop > 0) || (dy < 0 && el.scrollTop + el.clientHeight < el.scrollHeight - 1)) {
              canMove = true;
              break;
            }
          }
        }
        el = el.parentElement;
      }
      if (!canMove) ev.preventDefault();
    }, { passive: false });

    $('btnRefresh').addEventListener('click', () => {
      if (state.liveState !== 'online') reconnectLive({ manual: false });
      loadFolders();
      loadMessages();
    });

    $('btnToggleSidebar').addEventListener('click', () => {
      $('sidebar').classList.toggle('open');
      $('sidebarBackdrop').classList.toggle('hidden');
    });
    $('sidebarBackdrop').addEventListener('click', closeMobileSidebar);

    $('searchForm').addEventListener('submit', (ev) => {
      ev.preventDefault();
      state.query = $('searchInput').value.trim();
      state.searchScope = 'headers';
      state.page = 1;
      if (state.query) recordRecentSearch(state.query);
      $('btnClearSearch').classList.toggle('hidden', !state.query);
      loadMessages();
    });
    $('searchInput').addEventListener('input', () => {
      const val = $('searchInput').value.trim();
      $('btnClearSearch').classList.toggle('hidden', !val);
      if (!val && state.query) {
        clearSearch();
      }
    });
    $('searchInput').addEventListener('search', () => {
      if (!$('searchInput').value.trim() && state.query) {
        clearSearch();
      }
    });
    $('btnClearSearch').addEventListener('click', () => clearSearch());
    $('btnResetSearchBar').addEventListener('click', () => clearSearch());
    $('btnToggleSearchScope').addEventListener('click', () => {
      state.searchScope = state.searchScope === 'full' ? 'headers' : 'full';
      state.page = 1;
      loadMessages();
    });

    document.querySelectorAll('.filter-chip').forEach((btn) => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('.filter-chip').forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        state.filter = btn.dataset.filter;
        state.page = 1;
        loadMessages();
      });
    });

    $('chkSelectAll').addEventListener('change', (ev) => {
      if (ev.target.checked) state.messages.forEach((m) => state.selectedUids.add(m.uid));
      else state.selectedUids.clear();
      state.selectionAnchorUid = null;
      state.shiftBaseSelectedUids = null;
      syncSelectedRowsInDom();
      focusMessageListEl();
    });

    $('btnBulkClear').addEventListener('click', () => clearSelection());
    $('btnBulkMove').addEventListener('click', () => openMoveFolderModal(Array.from(state.selectedUids)));
    $('btnBulkRead').addEventListener('click', () => setFlags(Array.from(state.selectedUids), { seen: true }));
    $('btnBulkUnread').addEventListener('click', () => setFlags(Array.from(state.selectedUids), { seen: false }));
    $('btnBulkStar').addEventListener('click', () => {
      const uids = Array.from(state.selectedUids);
      if (uids.length === 0) return;
      const visibleSelected = state.messages.filter((m) => state.selectedUids.has(m.uid));
      const allFlagged = visibleSelected.length > 0 && visibleSelected.every((m) => m.isFlagged);
      setFlags(uids, { flagged: !allFlagged });
    });
    $('btnBulkDelete').addEventListener('click', () => deleteMessages(Array.from(state.selectedUids)));

    $('btnCloseMoveFolder').addEventListener('click', () => closeMoveFolderModal());
    $('moveFolderModal').addEventListener('click', (ev) => {
      if (ev.target === $('moveFolderModal')) closeMoveFolderModal();
    });
    $('moveFolderFilter').addEventListener('input', () => {
      state.moveFolderActiveIdx = 0;
      renderMoveFolderModalList();
    });
    $('moveFolderFilter').addEventListener('keydown', (ev) => {
      const items = Array.from(document.querySelectorAll('#moveFolderList .move-folder-item'));
      if (items.length === 0) return;
      if (ev.key === 'ArrowDown') {
        ev.preventDefault();
        state.moveFolderActiveIdx = (state.moveFolderActiveIdx + 1) % items.length;
        items.forEach((el, i) => el.classList.toggle('active', i === state.moveFolderActiveIdx));
        items[state.moveFolderActiveIdx].scrollIntoView({ block: 'nearest' });
      } else if (ev.key === 'ArrowUp') {
        ev.preventDefault();
        state.moveFolderActiveIdx = (state.moveFolderActiveIdx - 1 + items.length) % items.length;
        items.forEach((el, i) => el.classList.toggle('active', i === state.moveFolderActiveIdx));
        items[state.moveFolderActiveIdx].scrollIntoView({ block: 'nearest' });
      } else if (ev.key === 'Enter') {
        ev.preventDefault();
        const target = items[state.moveFolderActiveIdx] || items[0];
        if (target) target.click();
      }
    });

    $('btnPrevPage').addEventListener('click', () => { if (state.page > 1) { state.page--; loadMessages(); } });
    $('btnNextPage').addEventListener('click', () => { state.page++; loadMessages(); });

    $('btnNewFolder').addEventListener('click', async () => {
      const name = await showPromptDialog({
        title: t('newFolderTitle'),
        message: t('promptFolderName'),
        confirmLabel: t('createBtn')
      });
      if (!name || !name.trim()) return;
      try {
        await api('/api/folders', { method: 'POST', json: { name: name.trim() } });
        scheduleRealtimeRefresh();
      } catch (e) { showToast(e.message); }
    });

    $('btnEmptyFolder').addEventListener('click', async () => {
      const f = state.folders.find((x) => x.fullName === state.currentFolder);
      if (!f) return;
      const fname = folderDisplayName(f);
      const ok = await showConfirmDialog({
        title: t('emptyFolderTitle'),
        message: t('confirmEmptyFolder', { name: fname, n: f.totalCount }),
        hint: t('cannotUndoHint'),
        confirmLabel: t('emptyFolderBtn'),
        tone: 'danger',
        icon: 'trash'
      });
      if (!ok) return;
      try {
        await api('/api/folders/empty', { method: 'POST', json: { fullName: f.fullName } });
        clearReader();
        showToast(t('folderEmptiedOk', { name: fname }));
        scheduleRealtimeRefresh();
      } catch (e) { showToast(e.message); }
    });

    $('btnDialogCancel').addEventListener('click', () => {
      const isPrompt = !$('dialogInputWrap').classList.contains('hidden');
      closeDialog(isPrompt ? null : false);
    });
    $('btnDialogConfirm').addEventListener('click', () => {
      const isPrompt = !$('dialogInputWrap').classList.contains('hidden');
      closeDialog(isPrompt ? $('dialogInput').value : true);
    });
    $('dialogModal').addEventListener('click', (ev) => {
      if (ev.target === $('dialogModal')) {
        const isPrompt = !$('dialogInputWrap').classList.contains('hidden');
        closeDialog(isPrompt ? null : false);
      }
    });
    $('dialogInput').addEventListener('keydown', (ev) => {
      if (ev.key === 'Enter') {
        ev.preventDefault();
        closeDialog($('dialogInput').value);
      }
    });

    $('btnBackToList').addEventListener('click', () => document.querySelector('.workspace').classList.remove('reading'));
    $('btnReply').addEventListener('click', () => state.activeMessage && openCompose('reply', state.activeMessage));
    $('btnReplyAll').addEventListener('click', () => state.activeMessage && openCompose('replyAll', state.activeMessage));
    $('btnForward').addEventListener('click', () => {
      closeReaderPopovers();
      if (state.activeMessage) openCompose('forward', state.activeMessage, { includeAttachments: true });
    });
    $('btnForwardMenu').addEventListener('click', (ev) => {
      ev.stopPropagation();
      toggleReaderPopover('forwardMenu', 'btnForwardMenu');
    });
    $('btnForwardWithAttItem').addEventListener('click', () => {
      closeReaderPopovers();
      if (state.activeMessage) openCompose('forward', state.activeMessage, { includeAttachments: true });
    });
    $('btnForwardNoAtt').addEventListener('click', () => {
      closeReaderPopovers();
      if (state.activeMessage) openCompose('forward', state.activeMessage, { includeAttachments: false });
    });
    $('btnReaderMove').addEventListener('click', (ev) => {
      ev.stopPropagation();
      if (state.selectedUids.size > 0) {
        openMoveFolderModal(Array.from(state.selectedUids));
        return;
      }
      renderMoveDropdowns();
      toggleReaderPopover('readerMoveMenu', 'btnReaderMove');
    });
    $('btnRestoreSrcAtts').addEventListener('click', () => {
      state.composeSourceAtts = state.composeAllSourceAtts.map((a) => ({ ...a }));
      renderComposeAttachments();
      markComposeDirty();
    });
    $('btnEditDraft').addEventListener('click', () => state.activeMessage && openCompose('draft', state.activeMessage));
    $('btnReaderUnread').addEventListener('click', () => state.activeMessage && setFlags([state.activeMessage.uid], { seen: false }));
    $('btnReaderStar').addEventListener('click', () => state.activeMessage && setFlags([state.activeMessage.uid], { flagged: !state.activeMessage.isFlagged }));
    $('btnReaderDelete').addEventListener('click', () => state.activeMessage && deleteMessages([state.activeMessage.uid]));
    $('btnLoadRemoteImages').addEventListener('click', () => {
      if (state.activeMessage) openMessage(state.activeMessage.folder, state.activeMessage.uid, true);
    });
    $('btnAlwaysLoadSender').addEventListener('click', async () => {
      if (!state.activeMessage) return;
      const sender = String(state.activeMessage.fromAddress || '').trim().toLowerCase();
      if (!sender) return;
      const ok = await showConfirmDialog({
        title: t('alwaysLoadTitle'),
        message: t('alwaysLoadMsg'),
        detail: sender,
        confirmLabel: t('alwaysLoadBtn'),
        tone: 'warning',
        icon: 'warning'
      });
      if (!ok) return;
      const list = new Set(state.acctPrefs.trustedImageSenders || []);
      list.add(sender);
      state.acctPrefs.trustedImageSenders = Array.from(list).sort();
      if (state.session?.email) saveAccountPrefs(state.session.email, state.acctPrefs);
      showToast(t('alwaysLoadSavedOk', { sender }));
      await openMessage(state.activeMessage.folder, state.activeMessage.uid, true);
    });
    $('btnReaderHeaders').addEventListener('click', () => {
      closeReaderPopovers();
      if (!state.activeMessage) return;
      $('headersPre').textContent = state.activeMessage.keyHeaders || '-';
      $('headersModal').classList.remove('hidden');
    });
    $('btnReaderEml').addEventListener('click', () => {
      closeReaderPopovers();
      if (!state.activeMessage) return;
      const url = `/api/messages/raw?folder=${encodeURIComponent(state.activeMessage.folder)}&uid=${state.activeMessage.uid}`;
      downloadProtectedFile(url, `message-${state.activeMessage.uid}.eml`);
    });
    $('btnReaderPrint').addEventListener('click', () => {
      closeReaderPopovers();
      if (!state.activeMessage) return;
      const w = window.open('', '_blank', 'width=820,height=720');
      if (!w) return;
      try { w.opener = null; } catch {}
      const d = state.activeMessage;
      const cspImg = d.remoteImagesLoaded ? 'data: https: http:' : 'data:';
      const safePrintBody = sanitizeForCompose(d.htmlBody || '');
      w.document.write(`<!doctype html><html><head><meta charset="utf-8"><meta name="referrer" content="no-referrer"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src ${cspImg};"><title>${escapeHtml(d.subject)}</title><style>body{font-family:Arial,sans-serif;padding:24px;color:#111;}hr{border:0;border-top:1px solid #ccc;margin:12px 0;}img{max-width:100%;height:auto;}</style></head><body><h2>${escapeHtml(d.subject)}</h2><div><strong>From:</strong> ${escapeHtml(d.fromName || d.fromAddress)} &lt;${escapeHtml(d.fromAddress)}&gt;</div><div><strong>Date:</strong> ${escapeHtml(fmtDateFull(d.dateUtc))}</div><hr>${safePrintBody}</body></html>`);
      w.document.close();
      w.focus();
      w.print();
    });

    $('btnCompose').addEventListener('click', () => { closeMobileSidebar(); openCompose('new'); });
    $('btnCloseCompose').addEventListener('click', () => closeComposeModal());
    $('btnDiscardDraft').addEventListener('click', () => discardComposeDraft());
    $('btnReconnectNow').addEventListener('click', () => reconnectLive({ manual: true }));
    $('btnComposeReconnect').addEventListener('click', () => reconnectLive({ manual: true }));
    $('btnConnModalRetry').addEventListener('click', () => reconnectLive({ manual: true }));
    $('btnConnModalRefresh').addEventListener('click', () => window.location.reload());
    $('btnConnModalLogin').addEventListener('click', async () => {
      const email = state.expiredSessionEmail || state.session?.email || '';
      state.expiredSessionEmail = '';
      state.connModalVisible = false;
      state.connModalDismissedForCompose = false;
      await showLogin({ addMode: false, prefillEmail: email });
    });
    $('btnConnModalKeepCompose').addEventListener('click', () => {
      state.connModalDismissedForCompose = true;
      renderConnectionModal();
    });
    for (const id of ['cmpTo', 'cmpCc', 'cmpBcc', 'cmpSubject', 'cmpEditor']) {
      $(id).addEventListener('input', () => markComposeDirty());
    }
    window.addEventListener('offline', () => {
      if (state.session) setLiveState('offline');
    });
    window.addEventListener('online', () => {
      if (state.session) reconnectLive({ manual: false });
    });
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState !== 'visible' || !state.session) return;
      if (navigator.onLine === false) {
        setLiveState('offline');
      } else if (!state.hub || state.hub.state !== signalR.HubConnectionState.Connected) {
        reconnectLive({ manual: false });
      }
    });
    $('btnToggleCcBcc').addEventListener('click', () => {
      $('cmpCcRow').classList.toggle('hidden');
      $('cmpBccRow').classList.toggle('hidden');
    });
    $('composeForm').addEventListener('submit', (ev) => { ev.preventDefault(); submitCompose(false); });
    $('btnSaveDraft').addEventListener('click', () => submitCompose(true));

    document.querySelectorAll('.ed-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        $('cmpEditor').focus();
        document.execCommand(btn.dataset.cmd, false, null);
        markComposeDirty();
      });
    });

    $('cmpFiles').addEventListener('change', (ev) => {
      addComposeFiles(ev.target.files);
      ev.target.value = '';
    });
    const ed = $('cmpEditor');
    ed.addEventListener('paste', (ev) => {
      const html = ev.clipboardData?.getData('text/html');
      if (html) {
        ev.preventDefault();
        document.execCommand('insertHTML', false, sanitizeForCompose(html, { stripColors: true }));
      }
    });
    ed.addEventListener('dragover', (ev) => { ev.preventDefault(); ed.classList.add('drag-over'); });
    ed.addEventListener('dragleave', () => ed.classList.remove('drag-over'));
    ed.addEventListener('drop', (ev) => {
      if (ev.dataTransfer.files && ev.dataTransfer.files.length > 0) {
        ev.preventDefault();
        ed.classList.remove('drag-over');
        addComposeFiles(ev.dataTransfer.files);
      }
    });

    function switchSettingsTab(tab) {
      const isFolders = tab === 'folders';
      $('btnSetTabGeneral').classList.toggle('active', !isFolders);
      $('btnSetTabGeneral').setAttribute('aria-selected', String(!isFolders));
      $('btnSetTabFolders').classList.toggle('active', isFolders);
      $('btnSetTabFolders').setAttribute('aria-selected', String(isFolders));
      $('setPanelGeneral').classList.toggle('hidden', isFolders);
      $('setPanelFolders').classList.toggle('hidden', !isFolders);
    }

    function populateSpecialFolderSelect(selEl, selectedValue) {
      selEl.innerHTML = '';
      const def = document.createElement('option');
      def.value = '';
      def.textContent = t('autoDetectOpt');
      selEl.appendChild(def);
      for (const f of state.folders) {
        if (!f.canSelect || f.role === 'inbox') continue;
        const opt = document.createElement('option');
        opt.value = f.fullName;
        const lbl = folderDisplayName(f);
        opt.textContent = lbl.toLowerCase() !== f.fullName.toLowerCase() ? `${lbl} (${f.fullName})` : f.fullName;
        if (selectedValue && f.fullName.toLowerCase() === selectedValue.toLowerCase()) opt.selected = true;
        selEl.appendChild(opt);
      }
    }

    function renderSettingsFoldersTable() {
      const tbody = $('settingsFoldersBody');
      if (!tbody) return;
      tbody.innerHTML = '';
      const subCount = state.folders.filter((f) => f.role === 'inbox' || f.isSubscribed).length;
      $('setFolderCountHint').textContent = t('foldersSubSummary', { sub: subCount, total: state.folders.length });

      const roleMap = I18N[currentLang()].folderRoles || {};
      for (const f of state.folders) {
        const tr = document.createElement('tr');
        const isInbox = f.role === 'inbox';
        const isSub = isInbox || !!f.isSubscribed;
        if (!isSub) tr.className = 'unsub';

        // Column 1: IMAP Subscription toggle
        const tdSub = document.createElement('td');
        const chk = document.createElement('input');
        chk.type = 'checkbox';
        chk.checked = isSub;
        chk.disabled = isInbox;
        chk.style.width = '16px';
        chk.style.height = '16px';
        chk.style.accentColor = 'var(--primary)';
        chk.style.cursor = isInbox ? 'not-allowed' : 'pointer';
        chk.addEventListener('change', async () => {
          const wantSub = chk.checked;
          chk.disabled = true;
          try {
            await api('/api/folders/subscription', {
              method: 'POST',
              json: { fullName: f.fullName, subscribed: wantSub }
            });
            f.isSubscribed = wantSub;
            if (state.acctPrefs.onlySubscribed === null) {
              state.acctPrefs.onlySubscribed = $('setOnlySubscribed').checked;
            }
            tr.classList.toggle('unsub', !wantSub);
            const newSub = state.folders.filter((x) => x.role === 'inbox' || x.isSubscribed).length;
            $('setFolderCountHint').textContent = t('foldersSubSummary', { sub: newSub, total: state.folders.length });
            renderFolders();
            renderMoveDropdowns();
            showToast(wantSub ? t('subscribedOk', { name: f.fullName }) : t('unsubscribedOk', { name: f.fullName }));
          } catch (e) {
            chk.checked = !wantSub;
            showToast(e.message);
          } finally {
            chk.disabled = false;
          }
        });
        tdSub.appendChild(chk);

        // Column 2: Real IMAP path + role + count
        const tdPath = document.createElement('td');
        const pathWrap = document.createElement('div');
        pathWrap.className = 'set-path-cell';
        pathWrap.style.paddingLeft = `${f.depth * 14}px`;
        const code = document.createElement('code');
        code.className = 'set-path-code';
        code.textContent = f.fullName;
        pathWrap.appendChild(code);
        if (f.role !== 'custom' && roleMap[f.role]) {
          const pill = document.createElement('span');
          pill.className = 'set-role-pill';
          pill.textContent = roleMap[f.role];
          pathWrap.appendChild(pill);
        }
        const cnt = document.createElement('span');
        cnt.className = 'set-cnt-pill';
        cnt.textContent = String(f.totalCount || 0);
        pathWrap.appendChild(cnt);
        tdPath.appendChild(pathWrap);

        // Column 3: Custom display name input
        const tdName = document.createElement('td');
        const nameWrap = document.createElement('div');
        nameWrap.className = 'set-name-wrap';
        const inp = document.createElement('input');
        inp.type = 'text';
        inp.className = 'set-name-inp';
        inp.dataset.folderPath = f.fullName;
        inp.value = state.acctPrefs?.folderNames?.[f.fullName] || '';
        inp.placeholder = autoFolderDisplayName(f);
        const resetBtn = document.createElement('button');
        resetBtn.type = 'button';
        resetBtn.className = 'icon-btn-sm' + (inp.value ? '' : ' hidden');
        resetBtn.title = t('resetNameTitle');
        resetBtn.innerHTML = '&times;';
        inp.addEventListener('input', () => resetBtn.classList.toggle('hidden', !inp.value.trim()));
        resetBtn.addEventListener('click', () => {
          inp.value = '';
          resetBtn.classList.add('hidden');
          inp.focus();
        });
        nameWrap.append(inp, resetBtn);
        tdName.appendChild(nameWrap);

        tr.append(tdSub, tdPath, tdName);
        tbody.appendChild(tr);
      }
    }

    function renderTrustedSendersList() {
      const wrap = $('trustedSendersList');
      if (!wrap) return;
      wrap.innerHTML = '';
      const list = state.acctPrefs?.trustedImageSenders || [];
      if (list.length === 0) {
        const empty = document.createElement('span');
        empty.className = 'muted-sm';
        empty.textContent = t('noTrustedSenders');
        wrap.appendChild(empty);
        return;
      }
      for (const sender of list) {
        const chip = document.createElement('span');
        chip.className = 'trusted-sender-chip';
        const txt = document.createElement('span');
        txt.textContent = sender;
        const del = document.createElement('button');
        del.type = 'button';
        del.className = 'trusted-sender-del';
        del.textContent = '×';
        del.addEventListener('click', () => {
          state.acctPrefs.trustedImageSenders = (state.acctPrefs.trustedImageSenders || []).filter((x) => x !== sender);
          if (state.session?.email) saveAccountPrefs(state.session.email, state.acctPrefs);
          renderTrustedSendersList();
          showToast(t('trustedSenderRemovedOk', { sender }));
        });
        chip.append(txt, del);
        wrap.appendChild(chip);
      }
    }

    function openSettingsModal(initialTab = 'general') {
      $('setDisplayName').value = state.acctPrefs.displayName || '';
      $('setSignature').value = state.acctPrefs.signature || '';
      $('setLang').value = currentLang();
      $('setTheme').value = state.prefs.theme || 'system';
      $('setPageSize').value = String(state.pageSize);
      $('setOnlySubscribed').checked = isOnlySubscribedEffective();
      $('setShowRealPaths').checked = !!state.acctPrefs.showRealPaths;
      populateSpecialFolderSelect($('setSentFolder'), state.acctPrefs?.specialFolders?.sent || '');
      populateSpecialFolderSelect($('setDraftsFolder'), state.acctPrefs?.specialFolders?.drafts || '');
      populateSpecialFolderSelect($('setTrashFolder'), state.acctPrefs?.specialFolders?.trash || '');
      renderTrustedSendersList();
      renderSettingsFoldersTable();
      updatePwaInstallUi();
      switchSettingsTab(initialTab);
      $('settingsVersion').textContent = `nextxch-litewebmail v${state.config?.version || '1.0.0'}`;
      $('settingsModal').classList.remove('hidden');
    }

    $('btnSortOrder')?.addEventListener('click', () => {
      state.sortOrder = state.sortOrder === 'asc' ? 'desc' : 'asc';
      state.prefs.sortOrder = state.sortOrder;
      savePrefs();
      updateSortOrderButton();
      state.page = 1;
      loadMessages();
    });

    $('btnSetTabGeneral').addEventListener('click', () => switchSettingsTab('general'));
    $('btnSetTabFolders').addEventListener('click', () => switchSettingsTab('folders'));
    $('btnSettings').addEventListener('click', () => openSettingsModal('general'));
    $('btnManageFolders').addEventListener('click', () => { closeMobileSidebar(); openSettingsModal('folders'); });
    $('btnCloseSettings').addEventListener('click', () => $('settingsModal').classList.add('hidden'));
    $('btnSaveSettings').addEventListener('click', () => {
      const folderNames = {};
      document.querySelectorAll('#settingsFoldersBody input[data-folder-path]').forEach((inp) => {
        const val = inp.value.trim();
        if (val) folderNames[inp.dataset.folderPath] = val;
      });
      state.acctPrefs = {
        displayName: $('setDisplayName').value.trim(),
        signature: $('setSignature').value,
        onlySubscribed: $('setOnlySubscribed').checked,
        showRealPaths: $('setShowRealPaths').checked,
        folderNames,
        specialFolders: {
          sent: $('setSentFolder').value || '',
          drafts: $('setDraftsFolder').value || '',
          trash: $('setTrashFolder').value || ''
        },
        trustedImageSenders: state.acctPrefs?.trustedImageSenders || []
      };
      if (state.session?.email) {
        saveAccountPrefs(state.session.email, state.acctPrefs);
      }
      const prevPageSize = state.pageSize;
      const nextPageSize = normalizePageSize($('setPageSize').value);
      state.prefs.lang = $('setLang').value;
      state.prefs.theme = $('setTheme').value;
      state.prefs.pageSize = nextPageSize;
      state.pageSize = nextPageSize;
      savePrefs();
      applyI18n();
      applyTheme();
      renderFolders();
      renderMoveDropdowns();
      $('settingsModal').classList.add('hidden');
      showToast(t('settingsSaved'));
      if (nextPageSize !== prevPageSize && state.session) {
        state.page = 1;
        loadMessages();
      }
    });

    $('btnCloseHeaders').addEventListener('click', () => $('headersModal').classList.add('hidden'));
    $('btnOkHeaders').addEventListener('click', () => $('headersModal').classList.add('hidden'));
    $('btnCopyHeaders').addEventListener('click', async () => {
      try { await navigator.clipboard.writeText($('headersPre').textContent); showToast(t('copied')); } catch {}
    });

    document.addEventListener('keydown', (ev) => {
      if (ev.key === 'Escape' && state.addingAccount) {
        cancelAddAccount();
        return;
      }
      if (!state.session) return;
      if (ev.key === 'Escape') {
        if (!$('connectionModal').classList.contains('hidden')) {
          return;
        }
        if (!$('accountMenu').classList.contains('hidden')) {
          closeAccountMenu();
          return;
        }
        if (!$('dialogModal').classList.contains('hidden')) {
          const isPrompt = !$('dialogInputWrap').classList.contains('hidden');
          closeDialog(isPrompt ? null : false);
          return;
        }
        if (!$('moveFolderModal').classList.contains('hidden')) {
          closeMoveFolderModal();
          return;
        }
        if (!$('msgContextMenu').classList.contains('hidden')) {
          closeMsgContextMenu();
          return;
        }
        const hadOpenOverlay = !$('composeModal').classList.contains('hidden')
          || !$('settingsModal').classList.contains('hidden')
          || !$('headersModal').classList.contains('hidden')
          || !$('searchModal').classList.contains('hidden')
          || !$('readerActionsModal').classList.contains('hidden')
          || !$('readerMoveMenu').classList.contains('hidden')
          || !$('readerMoreMenu').classList.contains('hidden')
          || !$('forwardMenu').classList.contains('hidden');
        closeComposeModal();
        $('settingsModal').classList.add('hidden');
        $('headersModal').classList.add('hidden');
        closeSearchModal();
        closeReaderActionsSheet();
        closeReaderPopovers();
        if (!hadOpenOverlay && state.selectedUids.size > 0) {
          clearSelection();
        }
        return;
      }
      const hasModalOpen = !($('connectionModal').classList.contains('hidden')
        && $('dialogModal').classList.contains('hidden')
        && $('moveFolderModal').classList.contains('hidden')
        && $('composeModal').classList.contains('hidden')
        && $('settingsModal').classList.contains('hidden')
        && $('headersModal').classList.contains('hidden')
        && $('searchModal').classList.contains('hidden')
        && $('readerActionsModal').classList.contains('hidden'));
      if (hasModalOpen) {
        if ((ev.ctrlKey || ev.metaKey) && ev.key === 'Enter' && !$('composeModal').classList.contains('hidden')) {
          ev.preventDefault();
          submitCompose(false);
        }
        return;
      }
      const activeEl = document.activeElement;
      const tag = (activeEl?.tagName || '').toLowerCase();
      if (tag === 'input' || tag === 'textarea' || tag === 'select' || activeEl?.isContentEditable) return;

      // Cmd/Ctrl + A: select all messages on current page
      if ((ev.ctrlKey || ev.metaKey) && !ev.altKey && ev.key.toLowerCase() === 'a') {
        if (state.messages.length > 0) {
          ev.preventDefault();
          state.messages.forEach((m) => state.selectedUids.add(m.uid));
          state.shiftBaseSelectedUids = null;
          if (state.selectionAnchorUid === null) state.selectionAnchorUid = state.messages[0].uid;
          if (state.focusedUid === null) state.focusedUid = state.messages[state.messages.length - 1].uid;
          syncSelectedRowsInDom();
        }
        return;
      }

      // macOS Cmd + Backspace: delete selected or active message
      if (ev.metaKey && ev.key === 'Backspace') {
        if (state.selectedUids.size > 0) { ev.preventDefault(); deleteMessages(Array.from(state.selectedUids)); }
        else if (state.activeMessage) { ev.preventDefault(); deleteMessages([state.activeMessage.uid]); }
        return;
      }

      // Arrow / Home / End navigation & Shift+Arrow range multi-select
      if (!ev.ctrlKey && !ev.metaKey && !ev.altKey) {
        if (ev.key === 'ArrowDown') {
          ev.preventDefault();
          moveListCursor(1, ev.shiftKey);
          return;
        }
        if (ev.key === 'ArrowUp') {
          ev.preventDefault();
          moveListCursor(-1, ev.shiftKey);
          return;
        }
        if (ev.key === 'Home' && state.messages.length > 0) {
          ev.preventDefault();
          const first = state.messages[0];
          if (ev.shiftKey) selectRangeTo(first.uid);
          else {
            state.focusedUid = first.uid;
            state.selectionAnchorUid = first.uid;
            state.shiftBaseSelectedUids = null;
            syncSelectedRowsInDom();
            scrollRowIntoView(first.uid);
          }
          return;
        }
        if (ev.key === 'End' && state.messages.length > 0) {
          ev.preventDefault();
          const last = state.messages[state.messages.length - 1];
          if (ev.shiftKey) selectRangeTo(last.uid);
          else {
            state.focusedUid = last.uid;
            state.selectionAnchorUid = last.uid;
            state.shiftBaseSelectedUids = null;
            syncSelectedRowsInDom();
            scrollRowIntoView(last.uid);
          }
          return;
        }
        if (ev.key === ' ' && tag !== 'button' && tag !== 'a') {
          const targetUid = state.focusedUid ?? getActiveFolderUid() ?? state.messages[0]?.uid;
          if (targetUid) {
            ev.preventDefault();
            toggleSingleSelection(targetUid);
          }
          return;
        }
        if (ev.key === 'Enter' && tag !== 'button' && tag !== 'a') {
          const targetUid = state.focusedUid;
          const targetMsg = targetUid ? state.messages.find((m) => m.uid === targetUid) : null;
          if (targetMsg) {
            ev.preventDefault();
            openMessage(targetMsg.folder, targetMsg.uid, false);
          }
          return;
        }
      }

      if (ev.ctrlKey || ev.metaKey || ev.altKey) return;
      if (ev.key === '/') { ev.preventDefault(); $('searchInput').focus(); }
      else if (ev.key === 'c') { ev.preventDefault(); openCompose('new'); }
      else if (ev.key === 'm') {
        if (state.selectedUids.size > 0) { ev.preventDefault(); openMoveFolderModal(Array.from(state.selectedUids)); }
        else if (state.activeMessage) { ev.preventDefault(); openMoveFolderModal([state.activeMessage.uid]); }
      }
      else if (ev.key === 'r' && state.activeMessage) { ev.preventDefault(); openCompose('reply', state.activeMessage); }
      else if (ev.key === 'a' && state.activeMessage) { ev.preventDefault(); openCompose('replyAll', state.activeMessage); }
      else if (ev.key === 'f' && state.activeMessage) { ev.preventDefault(); openCompose('forward', state.activeMessage); }
      else if (ev.key === 'Delete') {
        if (state.selectedUids.size > 0) { ev.preventDefault(); deleteMessages(Array.from(state.selectedUids)); }
        else if (state.activeMessage) { ev.preventDefault(); deleteMessages([state.activeMessage.uid]); }
      }
    });
  }

  function loadPaneLayout() {
    try {
      const parsed = JSON.parse(localStorage.getItem(LAYOUT_STORAGE_KEY) || '{}');
      return {
        sidebarW: Number.isFinite(parsed.sidebarW) ? parsed.sidebarW : DEFAULT_SIDEBAR_W,
        listW: Number.isFinite(parsed.listW) ? parsed.listW : DEFAULT_LIST_W
      };
    } catch {
      return { sidebarW: DEFAULT_SIDEBAR_W, listW: DEFAULT_LIST_W };
    }
  }

  function applyPaneLayout(sidebarW, listW, persist = false) {
    const vw = window.innerWidth || 1280;
    const minReader = 300;
    let sb = Math.round(Math.max(170, Math.min(380, sidebarW)));
    const maxList = Math.max(280, Math.min(660, vw - sb - minReader));
    let lw = Math.round(Math.max(280, Math.min(maxList, listW)));
    if (vw > 980 && sb + lw > vw - minReader) {
      sb = Math.max(170, vw - minReader - lw);
    }
    document.documentElement.style.setProperty('--sidebar-w', `${sb}px`);
    document.documentElement.style.setProperty('--list-w', `${lw}px`);
    if (persist) {
      try { localStorage.setItem(LAYOUT_STORAGE_KEY, JSON.stringify({ sidebarW: sb, listW: lw })); } catch {}
    }
    return { sidebarW: sb, listW: lw };
  }

  function bindPaneResizers() {
    const saved = loadPaneLayout();
    let cur = applyPaneLayout(saved.sidebarW, saved.listW, false);

    function wireResizer(handleId, which) {
      const el = $(handleId);
      if (!el) return;
      el.addEventListener('dblclick', () => {
        if (which === 'sidebar') cur = applyPaneLayout(DEFAULT_SIDEBAR_W, cur.listW, true);
        else cur = applyPaneLayout(cur.sidebarW, DEFAULT_LIST_W, true);
      });
      el.addEventListener('pointerdown', (ev) => {
        if (window.innerWidth <= 980 || ev.button !== 0) return;
        ev.preventDefault();
        const startX = ev.clientX;
        const startSb = cur.sidebarW;
        const startLw = cur.listW;
        el.classList.add('dragging');
        document.body.classList.add('is-resizing');
        try { el.setPointerCapture(ev.pointerId); } catch {}

        const onMove = (mev) => {
          const dx = mev.clientX - startX;
          if (which === 'sidebar') {
            cur = applyPaneLayout(startSb + dx, startLw, false);
          } else {
            cur = applyPaneLayout(startSb, startLw + dx, false);
          }
        };
        const onUp = () => {
          el.classList.remove('dragging');
          document.body.classList.remove('is-resizing');
          cur = applyPaneLayout(cur.sidebarW, cur.listW, true);
          window.removeEventListener('pointermove', onMove);
          window.removeEventListener('pointerup', onUp);
          window.removeEventListener('pointercancel', onUp);
        };
        window.addEventListener('pointermove', onMove);
        window.addEventListener('pointerup', onUp);
        window.addEventListener('pointercancel', onUp);
      });
    }

    wireResizer('resizeSidebar', 'sidebar');
    wireResizer('resizeList', 'list');
    window.addEventListener('resize', () => {
      if (window.innerWidth > 980) {
        cur = applyPaneLayout(cur.sidebarW, cur.listW, false);
      }
    });
  }

  async function init() {
    applyTheme();
    bindPaneResizers();
    state.accounts = loadAccounts();
    bindEvents();

    if ('serviceWorker' in navigator) {
      navigator.serviceWorker.register('/sw.js').catch(() => {});
    }

    try {
      state.config = await api('/api/config', { skipAuth: true });
      document.title = state.config.brandTitle || 'nextxch-litewebmail';
      $('loginBrandTitle').textContent = state.config.brandTitle || 'nextxch-litewebmail';
      $('appBrandTitle').textContent = state.config.brandTitle || 'nextxch-litewebmail';
      $('customServerBox').classList.toggle('hidden', !state.config.enableCustomServerInput);
      $('loginPoweredBy').classList.toggle('hidden', !state.config.showPoweredBy);
      $('sidebarPoweredBy').classList.toggle('hidden', !state.config.showPoweredBy);
    } catch {}
    applyI18n();
    updatePwaInstallUi();

    clearInterval(state.keepaliveTimer);
    state.keepaliveTimer = setInterval(pingBackgroundAccounts, 15 * 60 * 1000);

    const urlParams = new URLSearchParams(window.location.search);
    const wantAddAccount = urlParams.get('addAccount') === '1';
    if (wantAddAccount) {
      try { window.history.replaceState(null, '', '/'); } catch {}
      await showLogin({ addMode: state.accounts.length > 0 });
      return;
    }

    // Build ordered candidate list: this tab's own sessionStorage token first,
    // then last active account & remaining accounts stored in this tab's sessionStorage.
    const candidates = [];
    const seenTok = new Set();
    const pushCandidate = (tok, lastFolder = 'INBOX') => {
      if (!tok || seenTok.has(tok)) return;
      seenTok.add(tok);
      candidates.push({ token: tok, lastFolder });
    };

    if (state.token) {
      const existing = state.accounts.find((a) => a.token === state.token);
      pushCandidate(state.token, existing?.lastFolder || 'INBOX');
    }
    const lastEmail = getLastAccountEmail();
    if (lastEmail) {
      const lastAcct = state.accounts.find((a) => a.email.toLowerCase() === lastEmail);
      if (lastAcct) pushCandidate(lastAcct.token, lastAcct.lastFolder || 'INBOX');
    }
    for (const a of state.accounts) {
      pushCandidate(a.token, a.lastFolder || 'INBOX');
    }

    for (const cand of candidates) {
      saveTabToken(cand.token);
      state.currentFolder = cand.lastFolder || 'INBOX';
      try {
        const me = await api('/api/auth/me');
        upsertAccount(me.email, cand.token, { lastFolder: state.currentFolder });
        await enterWorkspace(me);
        pingBackgroundAccounts();
        return;
      } catch {
        removeAccountByToken(cand.token);
        saveTabToken('');
      }
    }

    await showLogin({ addMode: false });
  }

  init();
})();
