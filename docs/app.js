/* Doudi Launcher public site — no build step. Release data comes from GitHub. */
(() => {
  'use strict';

  const REPO = 'OMGITSTX2/doudi-launcher';
  const RELEASES_URL = `https://github.com/${REPO}/releases`;
  const LATEST_DOWNLOAD = `https://github.com/${REPO}/releases/latest/download/DoudiLauncher.exe`;
  const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

  // ---------------------------------------------------------------- theme
  const rootEl = document.documentElement;
  const darkQuery = window.matchMedia('(prefers-color-scheme: dark)');
  const themeToggle = document.getElementById('themeToggle');
  const themeMetas = Array.from(document.querySelectorAll('meta[name="theme-color"]'));
  const THEME_KEY = 'doudi-theme';
  const effectiveTheme = () => rootEl.dataset.theme || (darkQuery.matches ? 'dark' : 'light');
  const syncThemeControl = () => {
    const dark = effectiveTheme() === 'dark';
    if (themeToggle) {
      themeToggle.setAttribute('aria-label', dark ? 'Switch to light theme' : 'Switch to dark theme');
    }
    if (rootEl.dataset.theme) {
      themeMetas.forEach((meta) => { meta.content = dark ? '#000000' : '#f5f5f7'; });
    }
  };
  const setTheme = (theme) => {
    const apply = () => {
      rootEl.dataset.theme = theme;
      try { localStorage.setItem(THEME_KEY, theme); } catch (error) { /* storage can be blocked */ }
      syncThemeControl();
    };
    if (typeof document.startViewTransition !== 'function' || reduceMotion.matches || !themeToggle) {
      apply();
      return;
    }
    const rect = themeToggle.getBoundingClientRect();
    const x = rect.left + rect.width / 2;
    const y = rect.top + rect.height / 2;
    const radius = Math.hypot(Math.max(x, window.innerWidth - x), Math.max(y, window.innerHeight - y));
    const transition = document.startViewTransition(apply);
    transition.ready.then(() => {
      document.documentElement.animate(
        { clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${radius}px at ${x}px ${y}px)`] },
        { duration: 480, easing: 'cubic-bezier(0.22, 1, 0.36, 1)', pseudoElement: '::view-transition-new(root)' }
      );
    }).catch(() => {});
  };
  themeToggle?.addEventListener('click', () => {
    setTheme(effectiveTheme() === 'dark' ? 'light' : 'dark');
  });
  darkQuery.addEventListener?.('change', syncThemeControl);
  syncThemeControl();

  // ---------------------------------------------------------------- hero decode
  const heroTitle = document.querySelector('.hero h1');
  if (heroTitle && !reduceMotion.matches) {
    const GLYPHS = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ#%&@+=';
    const letters = [];
    const walker = document.createTreeWalker(heroTitle, NodeFilter.SHOW_TEXT);
    const textNodes = [];
    while (walker.nextNode()) {
      if (walker.currentNode.nodeValue.trim()) textNodes.push(walker.currentNode);
    }
    const spokenText = textNodes.map((node) => node.nodeValue.trim()).join(' ');
    textNodes.forEach((node) => {
      const frag = document.createDocumentFragment();
      Array.from(node.nodeValue).forEach((ch) => {
        if (/[A-Za-z]/.test(ch)) {
          const span = document.createElement('span');
          span.textContent = ch;
          frag.appendChild(span);
          letters.push({ span, final: ch, delay: 140 + letters.length * 18, done: false });
        } else {
          frag.appendChild(document.createTextNode(ch));
        }
      });
      node.replaceWith(frag);
    });
    if (letters.length) {
      heroTitle.setAttribute('aria-label', spokenText);
      const flicker = () => {
        letters.forEach((item) => {
          if (!item.done) item.span.textContent = GLYPHS[Math.floor(Math.random() * GLYPHS.length)];
        });
      };
      flicker();
      const start = performance.now();
      const timer = window.setInterval(() => {
        const elapsed = performance.now() - start;
        let open = 0;
        letters.forEach((item) => {
          if (item.done) return;
          if (elapsed >= item.delay) {
            item.span.textContent = item.final;
            item.done = true;
          } else {
            open += 1;
          }
        });
        if (open) {
          flicker();
        } else {
          window.clearInterval(timer);
          letters.forEach((item) => item.span.replaceWith(document.createTextNode(item.final)));
          heroTitle.removeAttribute('aria-label');
        }
      }, 40);
    }
  }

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
    let current = 0;
    let timer = null;
    let paused = false;
    let userPaused = false;
    let manualSteps = 0;
    const dots = [];
    let placePill = () => {};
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
      placePill();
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
      // One pill highlight slides between the dots as the active tab changes.
      const indicator = document.createElement('span');
      indicator.className = 'carousel-dot-pill';
      indicator.setAttribute('aria-hidden', 'true');
      dotsWrap.appendChild(indicator);
      let pillPlaced = false;
      placePill = (instant = false) => {
        const activeDot = dots[current];
        if (!activeDot) return;
        const x = activeDot.offsetLeft + (activeDot.offsetWidth - 24) / 2;
        if (instant || !pillPlaced) {
          indicator.style.transition = 'none';
          indicator.style.transform = `translateX(${x}px)`;
          void indicator.offsetWidth;
          indicator.style.transition = '';
          pillPlaced = true;
        } else {
          indicator.style.transform = `translateX(${x}px)`;
        }
      };
      window.addEventListener('resize', () => window.requestAnimationFrame(() => placePill(true)));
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

  // ---------------------------------------------------------------- checkmarks
  const checkList = document.querySelector('.check-list');
  if (checkList && 'IntersectionObserver' in window && !reduceMotion.matches) {
    checkList.classList.add('will-draw');
    const observer = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (!entry.isIntersecting) return;
        checkList.classList.add('is-drawn');
        observer.disconnect();
      });
    }, { threshold: 0.35 });
    observer.observe(checkList);
  }

  // ---------------------------------------------------------------- cards grow in
  const featureGrids = Array.from(document.querySelectorAll('.feature-grid'));
  if (featureGrids.length && 'IntersectionObserver' in window && !reduceMotion.matches) {
    const cards = [];
    featureGrids.forEach((grid) => {
      Array.from(grid.children).forEach((card, index) => {
        if (!card.classList.contains('feature-card')) return;
        card.style.setProperty('--grow-delay', `${(index % 4) * 55}ms`);
        card.classList.add('will-grow');
        cards.push(card);
      });
    });
    const growObserver = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (!entry.isIntersecting) return;
        entry.target.classList.add('is-grown');
        growObserver.unobserve(entry.target);
      });
    }, { threshold: 0.15, rootMargin: '0px 0px -32px 0px' });
    cards.forEach((card) => growObserver.observe(card));
  }

  // ---------------------------------------------------------------- scroll progress + back to top
  const progressEl = document.getElementById('scrollProgress');
  const toTop = document.getElementById('toTop');
  const updateScrollUi = () => {
    const max = document.documentElement.scrollHeight - window.innerHeight;
    const ratio = max > 0 ? Math.min(Math.max(window.scrollY / max, 0), 1) : 0;
    if (progressEl) progressEl.style.setProperty('--progress', ratio.toFixed(4));
    if (toTop) toTop.classList.toggle('is-visible', window.scrollY > 620);
  };
  updateScrollUi();
  window.addEventListener('scroll', updateScrollUi, { passive: true });
  window.addEventListener('resize', updateScrollUi);
  toTop?.addEventListener('click', () => {
    window.scrollTo({ top: 0, behavior: reduceMotion.matches ? 'auto' : 'smooth' });
  });

  // ---------------------------------------------------------------- active nav link
  const navLinks = Array.from(document.querySelectorAll('.site-nav a[href^="#"]'));
  if (navLinks.length && 'IntersectionObserver' in window) {
    const navSections = navLinks
      .map((link) => document.querySelector(link.getAttribute('href')))
      .filter(Boolean);
    const setActiveNav = (id) => {
      navLinks.forEach((link) => {
        link.classList.toggle('is-active', link.getAttribute('href') === `#${id}`);
      });
    };
    const navObserver = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) setActiveNav(entry.target.id);
      });
    }, { rootMargin: '-48% 0px -48% 0px', threshold: 0 });
    navSections.forEach((section) => navObserver.observe(section));
  }

  // ---------------------------------------------------------------- spotlight + window tilt
  const finePointer = window.matchMedia('(hover: hover) and (pointer: fine)');
  const spotCards = Array.from(document.querySelectorAll('.bento-card, .feature-card'));
  if (spotCards.length && finePointer.matches && !reduceMotion.matches) {
    spotCards.forEach((card) => {
      card.addEventListener('pointermove', (event) => {
        const rect = card.getBoundingClientRect();
        card.style.setProperty('--mx', `${event.clientX - rect.left}px`);
        card.style.setProperty('--my', `${event.clientY - rect.top}px`);
      });
    });
  }
  const tiltFrame = document.querySelector('.hero-preview .window-frame');
  const tiltArea = tiltFrame ? tiltFrame.closest('.hero-preview') : null;
  if (tiltFrame && tiltArea && finePointer.matches && !reduceMotion.matches) {
    const clamp = (value) => Math.max(-1, Math.min(1, value));
    const maxTilt = 3;
    tiltArea.addEventListener('pointermove', (event) => {
      const rect = tiltFrame.getBoundingClientRect();
      const px = clamp((event.clientX - rect.left) / rect.width - 0.5);
      const py = clamp((event.clientY - rect.top) / rect.height - 0.5);
      tiltFrame.classList.add('is-tilting');
      tiltFrame.style.setProperty('--ry', `${(px * maxTilt * 2).toFixed(2)}deg`);
      tiltFrame.style.setProperty('--rx', `${(-py * maxTilt * 2).toFixed(2)}deg`);
    });
    tiltArea.addEventListener('pointerleave', () => {
      tiltFrame.classList.remove('is-tilting');
      tiltFrame.style.setProperty('--rx', '0deg');
      tiltFrame.style.setProperty('--ry', '0deg');
    });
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

  // The download size counts up from zero when release data arrives.
  const animateCount = (el, value, suffix) => {
    if (reduceMotion.matches || typeof window.requestAnimationFrame !== 'function') {
      el.textContent = `${value.toFixed(1)}${suffix}`;
      return;
    }
    const duration = 900;
    const started = performance.now();
    el.textContent = `0.0${suffix}`;
    const tick = (now) => {
      const progress = Math.max(0, Math.min((now - started) / duration, 1));
      const eased = 1 - Math.pow(1 - progress, 3);
      el.textContent = `${(value * eased).toFixed(1)}${suffix}`;
      if (progress < 1) window.requestAnimationFrame(tick);
    };
    window.requestAnimationFrame(tick);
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

  // Version labels roll their digits into place, like a small odometer.
  const rollVersion = (el, text) => {
    if (reduceMotion.matches || typeof el.animate !== 'function') {
      el.textContent = text;
      return;
    }
    const roll = document.createElement('span');
    roll.className = 'odo';
    roll.setAttribute('aria-hidden', 'true');
    let digit = 0;
    Array.from(text).forEach((ch) => {
      if (/\d/.test(ch)) {
        const target = Number(ch);
        const col = document.createElement('span');
        col.className = 'odo-col';
        const strip = document.createElement('span');
        strip.className = 'odo-strip';
        for (let n = 0; n <= 10 + target; n += 1) {
          const cell = document.createElement('span');
          cell.textContent = String(n % 10);
          strip.appendChild(cell);
        }
        col.appendChild(strip);
        roll.appendChild(col);
        strip.animate(
          [{ transform: 'translateY(0)' }, { transform: `translateY(-${10 + target}em)` }],
          { duration: 620 + digit * 70, easing: 'cubic-bezier(0.22, 1, 0.36, 1)', fill: 'both' }
        );
        digit += 1;
      } else {
        const plain = document.createElement('span');
        plain.textContent = ch;
        roll.appendChild(plain);
      }
    });
    const spoken = document.createElement('span');
    spoken.className = 'visually-hidden';
    spoken.textContent = text;
    el.textContent = '';
    el.append(roll, spoken);
  };

  const applyRelease = (release) => {
    const tag = release.tag_name || 'Latest release';
    const versionShort = tag.startsWith('v') ? tag : `v${tag}`;
    versionEls().forEach((el) => { rollVersion(el, tag); });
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

    const sizeText = asset ? formatBytes(asset.size) : '';
    const date = formatDate(release.published_at);
    metaEls().forEach((el) => {
      el.textContent = `Latest public release ${versionShort}`;
      if (sizeText) {
        el.append(' · ');
        const count = document.createElement('span');
        count.className = 'count-num';
        const match = sizeText.match(/^([\d.]+)(.*)$/);
        if (match && !reduceMotion.matches) animateCount(count, Number(match[1]), match[2]);
        else count.textContent = sizeText;
        el.append(count);
      }
      if (date) el.append(` · ${date}`);
      el.append(' · Self-contained exe');
    });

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
