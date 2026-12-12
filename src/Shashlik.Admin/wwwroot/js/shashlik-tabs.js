(function () {
  'use strict';

  function appendParam(url, key, val) {
    if (!url) return url;
    try {
      const u = new URL(url, window.location.origin);
      if (!u.searchParams.has(key)) {
        u.searchParams.set(key, val);
      }
      return u.pathname + u.search + u.hash;
    } catch {
      const sep = url.includes('?') ? '&' : '?';
      return url + sep + key + '=' + encodeURIComponent(val);
    }
  }

  function normalizePath(url) {
    try {
      const u = new URL(url, window.location.origin);
      u.searchParams.delete('_embed');
      u.searchParams.delete('_popup');
      return (u.pathname.replace(/\/+$/, '') || '/') + u.search;
    } catch {
      return url;
    }
  }

  const tabs = [];
  let activeId = null;
  let contextTargetId = null;
  let scrollOffset = 0;

  let els = {};

  function initShell(config) {
    els = {
      shell: document.getElementById('sa-shell'),
      tabsList: document.getElementById('sa-tabs-list'),
      tabsScroll: document.getElementById('sa-tabs-scroll'),
      stage: document.getElementById('sa-iframe-stage'),
      contextMenu: document.getElementById('sa-context-menu'),
      dropdownBtn: document.getElementById('sa-tabs-dropdown-btn'),
      dropdownMenu: document.getElementById('sa-tabs-dropdown-menu'),
      modalBackdrop: document.getElementById('sa-modal-backdrop'),
      modalDialog: document.getElementById('sa-modal-dialog'),
      modalTitle: document.getElementById('sa-modal-title'),
      modalIframe: document.getElementById('sa-modal-iframe'),
      toastContainer: document.getElementById('sa-toast-container'),
    };

    if (!els.shell || !els.tabsList || !els.stage) return;

    // 侧边栏折叠
    const toggleBtn = document.getElementById('sa-sidebar-toggle');
    if (toggleBtn) {
      toggleBtn.addEventListener('click', () => {
        els.shell.classList.toggle('sidebar-collapsed');
      });
    }

    // 侧边栏分组展开/收起
    document.querySelectorAll('.sa-nav-parent').forEach((parent) => {
      parent.addEventListener('click', () => {
        const folder = parent.closest('.sa-nav-folder');
        if (folder) folder.classList.toggle('open');
      });
    });

    // 侧边栏菜单点击 -> 打开 Tab
    document.querySelectorAll('.sa-nav-item[data-tab-url]').forEach((item) => {
      item.addEventListener('click', (e) => {
        e.preventDefault();
        const url = item.getAttribute('data-tab-url');
        const title = item.getAttribute('data-tab-title') || item.textContent.trim();
        openTab(url, title, { pinned: item.getAttribute('data-tab-pinned') === 'true' });
      });
    });

    // 左右滚动按钮
    const leftBtn = document.getElementById('sa-tabs-left');
    const rightBtn = document.getElementById('sa-tabs-right');
    if (leftBtn) leftBtn.addEventListener('click', () => scrollTabs(-180));
    if (rightBtn) rightBtn.addEventListener('click', () => scrollTabs(180));

    // 滚轮滚动标签栏
    els.tabsScroll.addEventListener('wheel', (e) => {
      if (Math.abs(e.deltaY) > 0) {
        e.preventDefault();
        scrollTabs(e.deltaY > 0 ? 120 : -120);
      }
    }, { passive: false });

    // 下拉操作菜单
    if (els.dropdownBtn && els.dropdownMenu) {
      els.dropdownBtn.addEventListener('click', (e) => {
        e.stopPropagation();
        els.dropdownMenu.classList.toggle('open');
        closeContextMenu();
      });
    }

    // 绑定下拉菜单和右键菜单操作
    document.querySelectorAll('[data-tab-cmd]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const cmd = btn.getAttribute('data-tab-cmd');
        const targetId = btn.closest('#sa-context-menu') ? (contextTargetId || activeId) : activeId;
        runCommand(cmd, targetId);
        closeMenus();
      });
    });

    document.addEventListener('click', closeMenus);

    // 弹窗关闭
    const modalClose = document.getElementById('sa-modal-close');
    if (modalClose) modalClose.addEventListener('click', () => closePopup());
    if (els.modalBackdrop) {
      els.modalBackdrop.addEventListener('click', (e) => {
        if (e.target === els.modalBackdrop) closePopup();
      });
    }

    // ESC 键关闭弹窗或退出全屏
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') {
        if (els.modalBackdrop && els.modalBackdrop.classList.contains('open')) {
          closePopup();
        } else if (els.shell.classList.contains('tabs-fullscreen')) {
          els.shell.classList.remove('tabs-fullscreen');
        }
      }
    });

    // 打开默认首页标签
    if (config && config.homeUrl) {
      openTab(config.homeUrl, config.homeTitle || '仪表盘', { pinned: true });
    }
  }

  function closeContextMenu() {
    if (els.contextMenu) els.contextMenu.classList.remove('open');
  }

  function closeMenus() {
    closeContextMenu();
    if (els.dropdownMenu) els.dropdownMenu.classList.remove('open');
  }

  function runCommand(cmd, targetId) {
    switch (cmd) {
      case 'refresh': refreshTab(targetId); break;
      case 'close': closeTab(targetId); break;
      case 'close-others': closeOthers(targetId); break;
      case 'close-left': closeSide(targetId, 'left'); break;
      case 'close-right': closeSide(targetId, 'right'); break;
      case 'close-all': closeAll(); break;
      case 'new-window': openInNewWindow(targetId); break;
      case 'fullscreen': els.shell.classList.toggle('tabs-fullscreen'); break;
    }
  }

  function openTab(url, title, opts) {
    opts = opts || {};
    const key = normalizePath(url);
    const existing = tabs.find((t) => t.key === key);
    if (existing) {
      activateTab(existing.id);
      if (opts.refreshIfOpen) refreshTab(existing.id);
      return existing.id;
    }

    const id = 'tab_' + Date.now() + '_' + Math.random().toString(36).slice(2, 6);
    const iframeUrl = appendParam(url, '_embed', '1');

    const li = document.createElement('li');
    li.className = 'sa-tab';
    li.dataset.tabId = id;
    li.innerHTML = `<span class="sa-tab-title"></span>` +
      (opts.pinned ? '' : `<span class="sa-tab-close" title="关闭">×</span>`);
    li.querySelector('.sa-tab-title').textContent = title || '新标签页';

    li.addEventListener('click', (e) => {
      if (e.target.classList.contains('sa-tab-close')) {
        e.stopPropagation();
        closeTab(id);
      } else {
        activateTab(id);
      }
    });

    li.addEventListener('contextmenu', (e) => {
      e.preventDefault();
      contextTargetId = id;
      if (els.dropdownMenu) els.dropdownMenu.classList.remove('open');
      if (els.contextMenu) {
        els.contextMenu.style.left = Math.min(e.clientX, window.innerWidth - 170) + 'px';
        els.contextMenu.style.top = Math.min(e.clientY, window.innerHeight - 260) + 'px';
        els.contextMenu.classList.add('open');
      }
    });

    // 中键关闭
    li.addEventListener('auxclick', (e) => {
      if (e.button === 1 && !opts.pinned) {
        e.preventDefault();
        closeTab(id);
      }
    });

    const iframe = document.createElement('iframe');
    iframe.className = 'sa-iframe-pane';
    iframe.dataset.tabId = id;
    iframe.src = iframeUrl;

    els.tabsList.appendChild(li);
    els.stage.appendChild(iframe);

    const tabObj = { id, key, url, title, pinned: !!opts.pinned, tabEl: li, iframeEl: iframe };
    tabs.push(tabObj);
    activateTab(id);
    return id;
  }

  function activateTab(id) {
    const tab = tabs.find((t) => t.id === id);
    if (!tab) return;

    activeId = id;
    tabs.forEach((t) => {
      const isAct = t.id === id;
      t.tabEl.classList.toggle('active', isAct);
      t.iframeEl.classList.toggle('active', isAct);
    });

    // 同步侧边栏高亮
    document.querySelectorAll('.sa-nav-item[data-tab-url]').forEach((item) => {
      const itemKey = normalizePath(item.getAttribute('data-tab-url'));
      const matched = itemKey === tab.key;
      item.classList.toggle('active', matched);
      if (matched) {
        const folder = item.closest('.sa-nav-folder');
        if (folder) folder.classList.add('open');
      }
    });

    ensureTabVisible(tab.tabEl);
  }

  function refreshTab(id) {
    const tab = tabs.find((t) => t.id === (id || activeId));
    if (!tab) return;
    try {
      tab.iframeEl.contentWindow.location.reload();
    } catch {
      tab.iframeEl.src = tab.iframeEl.src;
    }
  }

  function closeTab(id) {
    const idx = tabs.findIndex((t) => t.id === id);
    if (idx === -1 || tabs[idx].pinned) return;

    const [removed] = tabs.splice(idx, 1);
    removed.tabEl.remove();
    removed.iframeEl.remove();

    if (activeId === id) {
      const next = tabs[idx] || tabs[idx - 1] || tabs[0];
      if (next) activateTab(next.id);
    }
    clampScroll();
  }

  function closeOthers(id) {
    const keepId = id || activeId;
    tabs.slice().forEach((t) => {
      if (!t.pinned && t.id !== keepId) closeTab(t.id);
    });
    if (keepId) activateTab(keepId);
  }

  function closeSide(id, side) {
    const idx = tabs.findIndex((t) => t.id === id);
    if (idx === -1) return;
    tabs.slice().forEach((t, i) => {
      if (t.pinned) return;
      if (side === 'left' && i < idx) closeTab(t.id);
      if (side === 'right' && i > idx) closeTab(t.id);
    });
  }

  function closeAll() {
    tabs.slice().forEach((t) => {
      if (!t.pinned) closeTab(t.id);
    });
  }

  function openInNewWindow(id) {
    const tab = tabs.find((t) => t.id === (id || activeId));
    if (tab) window.open(tab.url, '_blank');
  }

  function scrollTabs(delta) {
    scrollOffset += delta;
    clampScroll();
  }

  function clampScroll() {
    if (!els.tabsScroll || !els.tabsList) return;
    const maxScroll = Math.max(0, els.tabsList.scrollWidth - els.tabsScroll.clientWidth);
    scrollOffset = Math.max(0, Math.min(scrollOffset, maxScroll));
    els.tabsList.style.transform = `translateX(${-scrollOffset}px)`;
  }

  function ensureTabVisible(tabEl) {
    if (!els.tabsScroll || !tabEl) return;
    const left = tabEl.offsetLeft;
    const right = left + tabEl.offsetWidth;
    const viewW = els.tabsScroll.clientWidth;
    if (left < scrollOffset) {
      scrollOffset = left;
    } else if (right > scrollOffset + viewW) {
      scrollOffset = right - viewW;
    }
    clampScroll();
  }

  function openPopup(url, title, width, height) {
    if (!els.modalBackdrop || !els.modalIframe) {
      window.location.href = url;
      return;
    }
    els.modalTitle.textContent = title || '操作';
    els.modalDialog.style.width = width || '820px';
    els.modalDialog.style.height = height || '82vh';
    els.modalIframe.src = appendParam(appendParam(url, '_embed', '1'), '_popup', '1');
    els.modalBackdrop.classList.add('open');
  }

  function closePopup(options) {
    options = options || {};
    if (els.modalBackdrop) els.modalBackdrop.classList.remove('open');
    if (els.modalIframe) els.modalIframe.src = 'about:blank';
    if (options.toastMessage) {
      toast(options.toastMessage, options.toastType || 'success');
    }
    if (options.refreshActiveTab) {
      refreshTab(activeId);
    }
  }

  function toast(message, type) {
    if (!els.toastContainer) return;
    const div = document.createElement('div');
    div.className = `sa-toast sa-toast-${type || 'success'}`;
    div.textContent = message;
    els.toastContainer.appendChild(div);
    setTimeout(() => {
      div.style.opacity = '0';
      div.style.transition = 'opacity 0.25s';
      setTimeout(() => div.remove(), 260);
    }, 2600);
  }

  // 在子 iframe 页面里绑定 data-sa-action 链接
  function bindEmbedActions(actionMode, popupW, popupH) {
    if (window.self === window.top) return;
    const parentTabs = window.top && window.top.ShashlikTabs;
    if (!parentTabs) return;

    document.querySelectorAll('a[data-sa-action]').forEach((link) => {
      link.addEventListener('click', (e) => {
        const mode = link.getAttribute('data-sa-mode') || actionMode || 'Popup';
        if (mode === 'InPlace') return;
        e.preventDefault();
        const url = link.getAttribute('href');
        const title = link.getAttribute('data-sa-title') || link.textContent.trim();
        if (mode === 'Popup') {
          parentTabs.openPopup(url, title, popupW, popupH);
        } else if (mode === 'NewTab') {
          parentTabs.open(url, title);
        }
      });
    });

    // 弹窗里的“取消”按钮直接关闭弹窗
    const isPopup = new URLSearchParams(window.location.search).get('_popup') === '1';
    if (isPopup) {
      document.querySelectorAll('[data-sa-cancel]').forEach((btn) => {
        btn.addEventListener('click', (e) => {
          e.preventDefault();
          parentTabs.closePopup();
        });
      });
    }
  }

  window.ShashlikTabs = {
    initShell,
    open: openTab,
    activate: activateTab,
    refresh: refreshTab,
    close: closeTab,
    closeOthers,
    closeAll,
    openPopup,
    closePopup,
    toast,
    bindEmbedActions
  };
})();
