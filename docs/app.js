/* Doudi Launcher public site — no build step. Release data comes from GitHub. */
(() => {
  'use strict';

  const REPO = 'OMGITSTX2/doudi-launcher';
  const RELEASES_URL = `https://github.com/${REPO}/releases`;
  const LATEST_DOWNLOAD = `https://github.com/${REPO}/releases/latest/download/DoudiLauncher.exe`;

  // ---------------------------------------------------------------- header
  const header = document.querySelector('.site-header');
  const navToggle = document.getElementById('navToggle');
  const siteNav = document.getElementById('siteNav');

  const updateHeader = () => {
    if (header) header.classList.toggle('is-scrolled', window.scrollY > 8);
  };
  updateHeader();
  window.addEventListener('scroll', updateHeader, { passive: true });

  if (navToggle && siteNav) {
    const navScrim = document.getElementById('navScrim');
    const closeNav = () => {
      siteNav.classList.remove('is-open');
      document.body.classList.remove('nav-open');
      navToggle.setAttribute('aria-expanded', 'false');
      navToggle.setAttribute('aria-label', 'Open menu');
    };
    navToggle.addEventListener('click', () => {
      const open = !siteNav.classList.contains('is-open');
      siteNav.classList.toggle('is-open', open);
      document.body.classList.toggle('nav-open', open);
      navToggle.setAttribute('aria-expanded', String(open));
      navToggle.setAttribute('aria-label', open ? 'Close menu' : 'Open menu');
    });
    navScrim?.addEventListener('click', closeNav);
    siteNav.querySelectorAll('a').forEach((link) => link.addEventListener('click', closeNav));
    document.addEventListener('keydown', (event) => {
      if (event.key === 'Escape' && siteNav.classList.contains('is-open')) {
        closeNav();
        navToggle.focus();
      }
    });
    window.addEventListener('resize', () => {
      if (window.innerWidth > 860) closeNav();
    });
  }

  // ---------------------------------------------------------------- carousel
  const carousel = document.getElementById('heroCarousel');
  const slides = carousel ? Array.from(carousel.querySelectorAll('.slide')) : [];
  const dotsWrap = document.getElementById('carouselDots');
  const prevBtn = document.getElementById('carouselPrev');
  const nextBtn = document.getElementById('carouselNext');
  const captionEl = carousel ? carousel.querySelector('[data-carousel-caption]') : null;
  const pauseBtn = document.getElementById('carouselPause');

  if (carousel && slides.length > 1) {
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    let current = 0;
    let timer = null;
    let paused = false;
    let userPaused = false;
    let manualSteps = 0;
    const dots = [];
    const noteManual = () => {
      manualSteps += 1;
      if (manualSteps === 3) carousel.classList.add('is-quick');
    };

    const show = (index, focusDot = false) => {
      current = (index + slides.length) % slides.length;
      slides.forEach((slide, i) => {
        const active = i === current;
        const wasActive = slide.classList.contains('is-active');
        slide.classList.toggle('is-leaving', wasActive && !active);
        slide.classList.toggle('is-active', active);
        slide.classList.toggle('is-entering', !wasActive && active);
        slide.setAttribute('aria-hidden', String(!active));
        if (active && captionEl) {
          const caption = slide.querySelector('figcaption');
          captionEl.textContent = (caption && caption.textContent.trim()) || slide.dataset.title || '';
        }
      });
      dots.forEach((dot, i) => {
        const active = i === current;
        dot.classList.toggle('is-active', active);
        dot.setAttribute('aria-selected', String(active));
        dot.tabIndex = active ? 0 : -1;
      });
      if (focusDot && dots[current]) dots[current].focus();
    };

    if (dotsWrap) {
      slides.forEach((slide, i) => {
        const dot = document.createElement('button');
        dot.type = 'button';
        dot.className = 'carousel-dot';
        dot.setAttribute('role', 'tab');
        dot.setAttribute('aria-label', `Show screenshot ${i + 1} of ${slides.length}: ${slide.dataset.title || 'Doudi Launcher'}`);
        dot.addEventListener('click', () => {
          noteManual();
          show(i);
          restart();
        });
        dotsWrap.appendChild(dot);
        dots.push(dot);
      });
    }

    const stop = () => {
      if (timer) {
        window.clearInterval(timer);
        timer = null;
      }
    };
    const start = () => {
      stop();
      if (paused || userPaused || reduceMotion.matches || document.hidden) return;
      timer = window.setInterval(() => show(current + 1), 6500);
    };
    const restart = () => {
      start();
    };

    const syncPauseButton = () => {
      if (!pauseBtn) return;
      pauseBtn.classList.toggle('is-paused', userPaused);
      pauseBtn.setAttribute('aria-label', userPaused ? 'Start automatic slideshow' : 'Pause automatic slideshow');
    };
    pauseBtn?.addEventListener('click', () => {
      userPaused = !userPaused;
      syncPauseButton();
      if (userPaused) stop();
      else start();
    });
    syncPauseButton();

    prevBtn?.addEventListener('click', () => { noteManual(); show(current - 1); restart(); });
    nextBtn?.addEventListener('click', () => { noteManual(); show(current + 1); restart(); });

    carousel.addEventListener('mouseenter', () => { paused = true; stop(); });
    carousel.addEventListener('mouseleave', () => { paused = false; start(); });
    carousel.addEventListener('focusin', () => { paused = true; stop(); });
    carousel.addEventListener('focusout', (event) => {
      if (!carousel.contains(event.relatedTarget)) {
        paused = false;
        start();
      }
    });
    carousel.addEventListener('keydown', (event) => {
      if (event.key === 'ArrowLeft') {
        event.preventDefault();
        noteManual();
        show(current - 1);
        restart();
      } else if (event.key === 'ArrowRight') {
        event.preventDefault();
        noteManual();
        show(current + 1);
        restart();
      }
    });
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) stop();
      else start();
    });
    reduceMotion.addEventListener?.('change', () => start());

    show(0);
    start();
  }

  // ---------------------------------------------------------------- latest release
  const versionEls = () => Array.from(document.querySelectorAll('[data-release-version]'));
  const metaEls = () => Array.from(document.querySelectorAll('[data-release-meta]'));
  const notesEl = document.querySelector('[data-release-notes]');
  const yearEl = document.querySelector('[data-year]');
  if (yearEl) yearEl.textContent = String(new Date().getFullYear());

  const formatBytes = (bytes) => {
    if (!Number.isFinite(bytes) || bytes <= 0) return '';
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  };

  const formatDate = (iso) => {
    const date = new Date(iso);
    if (Number.isNaN(date.getTime())) return '';
    return new Intl.DateTimeFormat('en', { day: 'numeric', month: 'long', year: 'numeric' }).format(date);
  };

  const escapeHtml = (value) => String(value)
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');

  const safeUrl = (url) => {
    try {
      const parsed = new URL(url, 'https://github.com');
      return parsed.protocol === 'https:' || parsed.protocol === 'http:' ? parsed.href : null;
    } catch {
      return null;
    }
  };

  const inlineMarkdown = (line) => {
    let html = escapeHtml(line);
    html = html.replace(/`([^`]+)`/g, '<code>$1</code>');
    html = html.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
    html = html.replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (match, label, url) => {
      const href = safeUrl(url);
      if (!href) return label;
      return `<a href="${escapeHtml(href)}" rel="noopener">${label}</a>`;
    });
    return html;
  };

  // Renders the release body from GitHub as simple, escaped HTML.
  const renderNotes = (body, tag) => {
    const lines = String(body || '').replace(/\r\n?/g, '\n').split('\n');
    const out = [];
    let inList = false;
    const closeList = () => {
      if (inList) {
        out.push('</ul>');
        inList = false;
      }
    };

    for (const raw of lines) {
      const line = raw.trimEnd();
      const trimmed = line.trim();
      if (!trimmed) {
        closeList();
        continue;
      }
      const heading = trimmed.match(/^(#{1,3})\s+(.*)$/);
      if (heading) {
        closeList();
        const level = heading[1].length === 1 ? 'p class="release-title"' : 'h3';
        const close = heading[1].length === 1 ? 'p' : 'h3';
        out.push(`<${level}>${inlineMarkdown(heading[2])}</${close}>`);
        continue;
      }
      const bullet = trimmed.match(/^[-*]\s+(.*)$/);
      if (bullet) {
        if (!inList) {
          out.push('<ul>');
          inList = true;
        }
        out.push(`<li>${inlineMarkdown(bullet[1])}</li>`);
        continue;
      }
      if (/^\d+[.)]\s+/.test(trimmed)) {
        if (!inList) {
          out.push('<ul>');
          inList = true;
        }
        out.push(`<li>${inlineMarkdown(trimmed.replace(/^\d+[.)]\s+/, ''))}</li>`);
        continue;
      }
      closeList();
      out.push(`<p>${inlineMarkdown(trimmed)}</p>`);
    }
    closeList();
    return out.join('\n') || `<p>See the <a href="${RELEASES_URL}" rel="noopener">release page on GitHub</a> for the latest changes.</p>`;
  };

  const applyRelease = (release) => {
    const tag = release.tag_name || 'Latest release';
    const versionShort = tag.startsWith('v') ? tag : `v${tag}`;
    versionEls().forEach((el) => { el.textContent = tag; });
    document.querySelectorAll('.release-badge').forEach((el) => {
      el.classList.remove('is-updated');
      void el.offsetWidth;
      el.classList.add('is-updated');
    });

    const asset = Array.isArray(release.assets)
      ? release.assets.find((item) => /\.exe$/i.test(item.name || ''))
      : null;
    if (asset?.browser_download_url) {
      document.querySelectorAll('[data-download-link]').forEach((link) => {
        link.href = asset.browser_download_url;
      });
    }

    const parts = [`Latest public release ${versionShort}`];
    const size = asset ? formatBytes(asset.size) : '';
    if (size) parts.push(size);
    const date = formatDate(release.published_at);
    if (date) parts.push(date);
    parts.push('Self-contained exe');
    metaEls().forEach((el) => { el.textContent = parts.join(' · '); });

    if (notesEl) {
      notesEl.innerHTML = renderNotes(release.body, tag);
    }
  };

  const loadLatestRelease = async () => {
    const controller = new AbortController();
    const timeout = window.setTimeout(() => controller.abort(), 9000);
    try {
      const response = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, {
        headers: { Accept: 'application/vnd.github+json' },
        signal: controller.signal,
      });
      if (!response.ok) throw new Error(`GitHub API ${response.status}`);
      const release = await response.json();
      applyRelease(release);
    } catch (error) {
      versionEls().forEach((el) => { el.textContent = 'Latest release'; });
      metaEls().forEach((el) => {
        el.textContent = 'Latest public release on GitHub · Self-contained exe · MIT license';
      });
      if (notesEl) {
        notesEl.innerHTML = `<p>Release details could not load right now. <a href="${RELEASES_URL}/latest" rel="noopener">Open the latest release on GitHub</a> to see the changes and download.</p>`;
      }
    } finally {
      window.clearTimeout(timeout);
    }
  };

  // Keep the direct download link working even before the API answers.
  document.querySelectorAll('[data-download-link]').forEach((link) => {
    if (!link.getAttribute('href')) link.href = LATEST_DOWNLOAD;
  });
  loadLatestRelease();
})();
