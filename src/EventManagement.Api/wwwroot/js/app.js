/* XYZ Events - single-page front end (vanilla JS, talks to /api with a JWT). */
(() => {
  'use strict';

  const ROLE = { Admin: 'SuperAdmin', Org: 'EventOrganiser', Part: 'Participant' };
  const CATEGORIES = ['Conference', 'Training', 'Workshop', 'Webinar', 'Hackathon', 'Cultural'];
  const ROLE_LABEL = { SuperAdmin: 'Super Admin', EventOrganiser: 'Event Organiser', Participant: 'Participant' };

  const state = {
    token: sessionStorage.getItem('token'),
    user: JSON.parse(sessionStorage.getItem('user') || 'null'),
    eventsPage: 1, eventsFilter: { search: '', category: '' }
  };

  const $app = document.getElementById('app');
  const $nav = document.getElementById('nav');
  const $toast = document.getElementById('toast');

  const isAdmin = () => state.user?.role === ROLE.Admin;
  const canManage = () => state.user?.role === ROLE.Admin || state.user?.role === ROLE.Org;

  // ---------------------------------------------------------------- helpers
  const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const fmt = (iso) => iso ? new Date(iso).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' }) : '-';
  const toLocalInput = (iso) => { const d = new Date(iso); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 16); };
  const badge = (s) => `<span class="badge ${esc(s)}">${esc(s)}</span>`;
  const options = (list, selected) => list.map((o) => `<option value="${esc(o)}" ${o === selected ? 'selected' : ''}>${esc(o)}</option>`).join('');

  let toastTimer;
  function toast(message, isError = false) {
    $toast.textContent = message;
    $toast.className = 'toast show' + (isError ? ' err' : '');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => ($toast.className = 'toast'), 3500);
  }

  async function api(path, { method = 'GET', body, raw = false } = {}) {
    const headers = { 'Content-Type': 'application/json' };
    if (state.token) headers.Authorization = 'Bearer ' + state.token;
    const res = await fetch('/api' + path, { method, headers, body: body ? JSON.stringify(body) : undefined });
    if (res.status === 401 && state.token) { logout(false); throw new Error('Your session expired. Please sign in again.'); }
    if (res.status === 204) return null;
    if (raw && res.ok) return res;
    const isJson = (res.headers.get('content-type') || '').includes('json');
    const data = isJson ? await res.json() : await res.text();
    if (!res.ok) {
      const errs = data && data.errors ? Object.values(data.errors).flat().join(' ') : '';
      throw new Error(errs || (data && (data.detail || data.title)) || 'Request failed (' + res.status + ')');
    }
    return data;
  }

  function setSession(auth) {
    state.token = auth.token; state.user = auth.user;
    sessionStorage.setItem('token', auth.token);
    sessionStorage.setItem('user', JSON.stringify(auth.user));
  }

  function logout(navigate = true) {
    state.token = null; state.user = null;
    sessionStorage.clear();
    renderNav();
    if (navigate) location.hash = '#/login';
  }

  const formData = (form) => Object.fromEntries(new FormData(form).entries());
  const errorBox = (msg) => msg ? `<div class="error" role="alert">${esc(msg)}</div>` : '';

  // ---------------------------------------------------------------- navigation
  function renderNav() {
    const link = (href, text) => `<a href="${href}" class="${location.hash.startsWith(href) ? 'active' : ''}">${text}</a>`;
    if (!state.user) { $nav.innerHTML = link('#/login', 'Sign in') + link('#/register', 'Register'); return; }
    let html = link('#/events', 'Events') + link('#/my-bookings', 'My bookings');
    if (canManage()) html += link('#/manage', 'Manage events') + link('#/dashboard', 'Dashboard');
    if (isAdmin()) html += link('#/users', 'Users');
    html += link('#/profile', esc(state.user.fullName) + ' (' + esc(ROLE_LABEL[state.user.role] || state.user.role) + ')');
    html += '<button data-action="logout">Sign out</button>';
    $nav.innerHTML = html;
  }

  // ---------------------------------------------------------------- pages
  const pages = {};

  pages.login = async () => `
    <div class="card narrow">
      <h1>Sign in</h1><p class="sub">Welcome back to XYZ Events.</p>
      <div id="err"></div>
      <form class="stack" data-form="login">
        <label>Email <input name="email" type="email" required autocomplete="username" /></label>
        <label>Password <input name="password" type="password" required autocomplete="current-password" /></label>
        <button class="btn">Sign in</button>
      </form>
      <p class="meta"><a href="#/forgot">Forgot password?</a> &middot; <a href="#/register">Create an account</a></p>
    </div>`;

  pages.register = async () => `
    <div class="card narrow">
      <h1>Create account</h1><p class="sub">Register as a participant to book events.</p>
      <div id="err"></div>
      <form class="stack" data-form="register">
        <label>Full name <input name="fullName" required minlength="2" /></label>
        <label>Email <input name="email" type="email" required /></label>
        <label>Password <input name="password" type="password" required minlength="8" autocomplete="new-password" />
          <span class="meta">At least 8 characters with upper-case, lower-case and a digit.</span></label>
        <button class="btn">Register</button>
      </form>
    </div>`;

  pages.forgot = async () => `
    <div class="card narrow">
      <h1>Forgot password</h1>
      <div id="err"></div>
      <form class="stack" data-form="forgot">
        <label>Email <input name="email" type="email" required /></label>
        <button class="btn">Send reset code</button>
      </form>
      <h2>Have a code?</h2>
      <form class="stack" data-form="reset">
        <label>Email <input name="email" type="email" required /></label>
        <label>Reset code <input name="token" required /></label>
        <label>New password <input name="newPassword" type="password" required minlength="8" autocomplete="new-password" /></label>
        <button class="btn secondary">Reset password</button>
      </form>
    </div>`;

  pages.events = async () => {
    const f = state.eventsFilter;
    const qs = new URLSearchParams({ page: state.eventsPage, pageSize: 9 });
    if (f.search) qs.set('search', f.search);
    if (f.category) qs.set('category', f.category);
    const data = await api('/events?' + qs);
    const pages_ = Math.max(1, Math.ceil(data.total / data.pageSize));

    const cards = data.items.map((e) => `
      <article class="card event-card">
        <div class="row spread"><span class="badge">${esc(e.category)}</span>${e.status !== 'Published' ? badge(e.status) : ''}</div>
        <h3><a href="#/events/${e.id}">${esc(e.title)}</a></h3>
        <div class="meta">${fmt(e.startUtc)}<br>${esc(e.venue)}</div>
        <div class="row spread">
          <span class="meta">${e.seatsLeft > 0 ? e.seatsLeft + ' of ' + e.capacity + ' seats left' : '<b>Full</b> - waitlist open'}</span>
          <a class="btn small" href="#/events/${e.id}">View</a>
        </div>
      </article>`).join('');

    return `
      <h1>Upcoming events</h1><p class="sub">Browse and book your seat.</p>
      <form class="row" data-form="filter" style="margin-bottom:16px">
        <input name="search" placeholder="Search title, venue..." value="${esc(f.search)}" style="max-width:280px" />
        <select name="category" style="max-width:180px"><option value="">All categories</option>${options(CATEGORIES, f.category)}</select>
        <button class="btn secondary">Filter</button>
      </form>
      ${data.items.length ? `<div class="grid">${cards}</div>` : '<div class="empty">No events found.</div>'}
      <div class="pager">
        <button class="btn secondary small" data-action="page" data-delta="-1" ${state.eventsPage <= 1 ? 'disabled' : ''}>Previous</button>
        <span class="meta">Page ${data.page} of ${pages_}</span>
        <button class="btn secondary small" data-action="page" data-delta="1" ${state.eventsPage >= pages_ ? 'disabled' : ''}>Next</button>
      </div>`;
  };

  pages.eventDetail = async (id) => {
    const [e, mine] = await Promise.all([api('/events/' + id), api('/bookings/my')]);
    const active = mine.find((b) => b.eventId === id && b.status !== 'Cancelled');
    const open = e.status === 'Published' && new Date(e.startUtc) > new Date();
    let action = '';
    if (active) {
      action = `<p>Your registration: ${badge(active.status)}</p>
        <button class="btn danger" data-action="cancel-booking" data-id="${active.id}" data-back="#/events/${e.id}">Cancel my booking</button>`;
    } else if (open) {
      action = `<button class="btn" data-action="book" data-id="${e.id}">${e.seatsLeft > 0 ? 'Book my seat' : 'Join waitlist'}</button>`;
    } else {
      action = '<p class="meta">Registration is not open for this event.</p>';
    }
    return `
      <p><a href="#/events">&larr; All events</a></p>
      <div class="card">
        <div class="row"><span class="badge">${esc(e.category)}</span>${badge(e.status)}</div>
        <h1>${esc(e.title)}</h1>
        <p class="meta">${fmt(e.startUtc)} - ${fmt(e.endUtc)} &middot; ${esc(e.venue)}<br>Organised by ${esc(e.organiserName || 'XYZ Events')}</p>
        <p style="white-space:pre-wrap">${esc(e.description) || '<span class="meta">No description.</span>'}</p>
        <div class="progress"><div class="bar"><i style="width:${Math.min(100, e.confirmedCount * 100 / e.capacity)}%"></i></div></div>
        <p class="meta">${e.confirmedCount} / ${e.capacity} seats booked${e.waitlistedCount ? ' &middot; ' + e.waitlistedCount + ' on waitlist' : ''}</p>
        ${action}
      </div>`;
  };

  pages.myBookings = async () => {
    const list = await api('/bookings/my');
    const rows = list.map((b) => `
      <tr>
        <td><a href="#/events/${b.eventId}">${esc(b.eventTitle)}</a><div class="meta">${esc(b.eventVenue)}</div></td>
        <td>${fmt(b.eventStartUtc)}</td>
        <td>${badge(b.status)}${b.checkedInUtc ? ' <span class="meta">checked in</span>' : ''}</td>
        <td>${fmt(b.createdUtc)}</td>
        <td>${b.status !== 'Cancelled' && b.eventStatus === 'Published' && new Date(b.eventStartUtc) > new Date()
          ? `<button class="btn danger small" data-action="cancel-booking" data-id="${b.id}" data-back="#/my-bookings">Cancel</button>` : ''}</td>
      </tr>`).join('');
    return `<h1>My bookings</h1><p class="sub">Your full registration history.</p>
      ${list.length ? `<div class="table-wrap"><table><thead><tr><th>Event</th><th>Starts</th><th>Status</th><th>Booked</th><th></th></tr></thead><tbody>${rows}</tbody></table></div>`
        : '<div class="empty">You have not booked anything yet. <a href="#/events">Browse events</a></div>'}`;
  };

  pages.manage = async () => {
    const data = await api('/events?mine=true&pageSize=100');
    const rows = data.items.map((e) => `
      <tr>
        <td><a href="#/events/${e.id}">${esc(e.title)}</a><div class="meta">${esc(e.category)} &middot; ${esc(e.venue)}</div></td>
        <td>${fmt(e.startUtc)}</td>
        <td>${badge(e.status)}</td>
        <td>${e.confirmedCount}/${e.capacity}${e.waitlistedCount ? ' (+' + e.waitlistedCount + ' waiting)' : ''}</td>
        <td class="row">
          ${e.status === 'Draft' || e.status === 'Published' ? `<a class="btn secondary small" href="#/manage/${e.id}/edit">Edit</a>` : ''}
          ${e.status === 'Draft' ? `<button class="btn small" data-action="publish" data-id="${e.id}">Publish</button>` : ''}
          <a class="btn secondary small" href="#/manage/${e.id}/participants">Participants</a>
          ${e.status === 'Draft' || e.status === 'Published' ? `<button class="btn danger small" data-action="cancel-event" data-id="${e.id}">Cancel</button>` : ''}
          ${e.status === 'Draft' ? `<button class="btn danger small" data-action="delete-event" data-id="${e.id}">Delete</button>` : ''}
        </td>
      </tr>`).join('');
    return `
      <div class="row spread"><div><h1>Manage events</h1><p class="sub">${isAdmin() ? 'All events in the system.' : 'Events you organise.'}</p></div>
        <a class="btn" href="#/manage/new">+ New event</a></div>
      ${data.items.length ? `<div class="table-wrap"><table><thead><tr><th>Event</th><th>Starts</th><th>Status</th><th>Seats</th><th>Actions</th></tr></thead><tbody>${rows}</tbody></table></div>`
        : '<div class="empty">No events yet.</div>'}`;
  };

  pages.eventForm = async (id) => {
    const e = id ? await api('/events/' + id) : { title: '', description: '', category: 'Conference', venue: '', capacity: 50 };
    return `
      <p><a href="#/manage">&larr; Back</a></p>
      <div class="card"><h1>${id ? 'Edit event' : 'New event'}</h1>
      <div id="err"></div>
      <form class="stack" data-form="event" data-id="${id || ''}">
        <label>Title <input name="title" required maxlength="200" value="${esc(e.title)}" /></label>
        <label>Description <textarea name="description" rows="4" maxlength="4000">${esc(e.description)}</textarea></label>
        <div class="cols">
          <label>Category <select name="category">${options(CATEGORIES, e.category)}</select></label>
          <label>Venue <input name="venue" required maxlength="200" value="${esc(e.venue)}" /></label>
          <label>Starts <input name="start" type="datetime-local" required value="${e.startUtc ? toLocalInput(e.startUtc) : ''}" /></label>
          <label>Ends <input name="end" type="datetime-local" required value="${e.endUtc ? toLocalInput(e.endUtc) : ''}" /></label>
          <label>Capacity (seats) <input name="capacity" type="number" min="1" max="100000" required value="${esc(e.capacity)}" /></label>
        </div>
        <div class="row"><button class="btn">${id ? 'Save changes' : 'Create draft'}</button><a class="btn secondary" href="#/manage">Cancel</a></div>
      </form></div>`;
  };

  pages.participants = async (id) => {
    const [e, list] = await Promise.all([api('/events/' + id), api('/events/' + id + '/participants')]);
    const rows = list.map((p) => `
      <tr>
        <td>${esc(p.fullName)}<div class="meta">${esc(p.email)}</div></td>
        <td>${badge(p.status)}</td>
        <td>${fmt(p.bookedUtc)}</td>
        <td>${p.checkedInUtc ? 'Checked in ' + fmt(p.checkedInUtc) : ''}</td>
        <td class="row">
          ${p.status === 'Confirmed' && !p.checkedInUtc ? `<button class="btn small" data-action="check-in" data-id="${p.bookingId}" data-event="${id}">Check in</button>` : ''}
          ${p.status !== 'Cancelled' ? `<button class="btn danger small" data-action="cancel-participant" data-id="${p.bookingId}" data-event="${id}">Cancel</button>` : ''}
        </td>
      </tr>`).join('');
    return `
      <p><a href="#/manage">&larr; Back</a></p>
      <div class="row spread"><div><h1>${esc(e.title)}</h1>
        <p class="sub">${e.confirmedCount}/${e.capacity} confirmed &middot; ${e.waitlistedCount} waitlisted &middot; ${badge(e.status)}</p></div>
        <button class="btn secondary" data-action="csv" data-id="${id}">Download CSV</button></div>
      ${list.length ? `<div class="table-wrap"><table><thead><tr><th>Participant</th><th>Status</th><th>Booked</th><th>Attendance</th><th></th></tr></thead><tbody>${rows}</tbody></table></div>`
        : '<div class="empty">No registrations yet.</div>'}`;
  };

  pages.dashboard = async () => {
    const [d, rows] = await Promise.all([api('/reports/dashboard'), api('/reports/events')]);
    const stat = (v, l) => `<div class="stat"><b>${esc(v)}</b><span>${esc(l)}</span></div>`;
    const maxCat = Math.max(1, ...d.byCategory.map((c) => c.confirmed));
    const cat = d.byCategory.map((c) => `
      <tr><td>${esc(c.category)}</td><td>${c.events}</td><td>${c.confirmed}</td>
      <td style="width:40%"><div class="bar"><i style="width:${c.confirmed * 100 / maxCat}%"></i></div></td></tr>`).join('');
    const ev = rows.map((r) => `
      <tr><td><a href="#/manage/${r.eventId}/participants">${esc(r.title)}</a></td><td>${badge(r.status)}</td><td>${fmt(r.startUtc)}</td>
      <td>${r.confirmed}/${r.capacity}</td>
      <td style="min-width:120px"><div class="bar"><i style="width:${r.fillRatePercent}%"></i></div><span class="meta">${r.fillRatePercent}%</span></td>
      <td>${r.waitlisted}</td><td>${r.cancelled}</td><td>${r.attendanceRatePercent}%</td></tr>`).join('');
    return `
      <h1>Dashboard</h1><p class="sub">${isAdmin() ? 'System-wide' : 'Your events'} - live figures.</p>
      <div class="stats">
        ${stat(d.totalEvents, 'Events')}${stat(d.publishedEvents, 'Published')}${stat(d.draftEvents, 'Drafts')}${stat(d.upcomingEvents, 'Upcoming')}
        ${stat(d.totalConfirmed, 'Confirmed bookings')}${stat(d.totalWaitlisted, 'On waitlists')}${stat(d.totalCancelledBookings, 'Cancelled bookings')}
        ${stat(d.totalCheckedIn, 'Checked in')}${stat(d.averageFillRatePercent + '%', 'Avg. seat fill')}
        ${d.totalUsers != null ? stat(d.totalUsers, 'Registered users') : ''}
      </div>
      <h2>Bookings by category</h2>
      ${cat ? `<div class="table-wrap"><table><thead><tr><th>Category</th><th>Events</th><th>Confirmed</th><th></th></tr></thead><tbody>${cat}</tbody></table></div>` : '<div class="empty">No data yet.</div>'}
      <h2>Event report</h2>
      ${ev ? `<div class="table-wrap"><table><thead><tr><th>Event</th><th>Status</th><th>Starts</th><th>Seats</th><th>Fill</th><th>Waitlist</th><th>Cancelled</th><th>Attendance</th></tr></thead><tbody>${ev}</tbody></table></div>` : '<div class="empty">No events yet.</div>'}`;
  };

  pages.users = async () => {
    const list = await api('/users');
    const rows = list.map((u) => {
      const self = u.id === state.user.id;
      return `<tr>
        <td>${esc(u.fullName)}<div class="meta">${esc(u.email)}</div></td>
        <td><select data-change="role" data-id="${u.id}" ${self ? 'disabled' : ''}>
          ${Object.entries(ROLE_LABEL).map(([v, l]) => `<option value="${v}" ${v === u.role ? 'selected' : ''}>${l}</option>`).join('')}</select></td>
        <td>${u.isActive ? badge('Active').replace('badge Active', 'badge Confirmed') : badge('Disabled').replace('badge Disabled', 'badge Cancelled')}</td>
        <td>${self ? '' : `<button class="btn secondary small" data-action="toggle-user" data-id="${u.id}" data-active="${u.isActive}">${u.isActive ? 'Disable' : 'Enable'}</button>`}</td>
      </tr>`;
    }).join('');
    return `
      <h1>Users & roles</h1><p class="sub">Create organisers and manage who can do what.</p>
      <div class="card"><h2 style="margin-top:0">Add a user</h2><div id="err"></div>
        <form class="cols" data-form="create-user">
          <label>Full name <input name="fullName" required minlength="2" /></label>
          <label>Email <input name="email" type="email" required /></label>
          <label>Temporary password <input name="password" type="password" required minlength="8" autocomplete="new-password" /></label>
          <label>Role <select name="role">${Object.entries(ROLE_LABEL).map(([v, l]) => `<option value="${v}">${l}</option>`).join('')}</select></label>
          <div><button class="btn">Create user</button></div>
        </form></div>
      <h2>All users (${list.length})</h2>
      <div class="table-wrap"><table><thead><tr><th>User</th><th>Role</th><th>Status</th><th></th></tr></thead><tbody>${rows}</tbody></table></div>`;
  };

  pages.profile = async () => {
    const me = await api('/auth/me');
    return `
      <h1>My profile</h1><p class="sub">${esc(me.email)} &middot; ${esc(ROLE_LABEL[me.role] || me.role)}</p>
      <div class="cols">
        <div class="card"><h2 style="margin-top:0">Details</h2><div id="err"></div>
          <form class="stack" data-form="profile">
            <label>Full name <input name="fullName" required minlength="2" value="${esc(me.fullName)}" /></label>
            <label>Phone <input name="phoneNumber" value="${esc(me.phoneNumber)}" /></label>
            <button class="btn">Save</button>
          </form></div>
        <div class="card"><h2 style="margin-top:0">Change password</h2><div id="err2"></div>
          <form class="stack" data-form="password">
            <label>Current password <input name="currentPassword" type="password" required autocomplete="current-password" /></label>
            <label>New password <input name="newPassword" type="password" required minlength="8" autocomplete="new-password" /></label>
            <button class="btn">Update password</button>
          </form></div>
      </div>`;
  };

  // ---------------------------------------------------------------- router
  const PUBLIC = ['login', 'register', 'forgot'];

  async function route() {
    const parts = (location.hash.slice(2) || 'events').split('/');
    const [a, b, c] = parts;
    renderNav();

    if (!state.user && !PUBLIC.includes(a)) { location.hash = '#/login'; return; }
    if (state.user && PUBLIC.includes(a)) { location.hash = '#/events'; return; }
    if ((a === 'manage' || a === 'dashboard') && !canManage()) { location.hash = '#/events'; return; }
    if (a === 'users' && !isAdmin()) { location.hash = '#/events'; return; }

    $app.innerHTML = '<div class="empty">Loading...</div>';
    try {
      let html;
      if (a === 'events' && b) html = await pages.eventDetail(b);
      else if (a === 'manage' && b === 'new') html = await pages.eventForm();
      else if (a === 'manage' && b && c === 'edit') html = await pages.eventForm(b);
      else if (a === 'manage' && b && c === 'participants') html = await pages.participants(b);
      else if (a === 'my-bookings') html = await pages.myBookings();
      else if (pages[a]) html = await pages[a]();
      else html = '<div class="empty">Page not found.</div>';
      $app.innerHTML = html;
    } catch (err) {
      $app.innerHTML = errorBox(err.message);
    }
  }

  // ---------------------------------------------------------------- forms
  const showErr = (id, msg) => { const el = document.getElementById(id); if (el) el.innerHTML = errorBox(msg); else toast(msg, true); };

  const forms = {
    async login(f) {
      try { setSession(await api('/auth/login', { method: 'POST', body: formData(f) })); location.hash = '#/events'; route(); }
      catch (e) { showErr('err', e.message); }
    },
    async register(f) {
      try { setSession(await api('/auth/register', { method: 'POST', body: formData(f) })); toast('Welcome aboard!'); location.hash = '#/events'; route(); }
      catch (e) { showErr('err', e.message); }
    },
    async forgot(f) {
      try {
        const r = await api('/auth/forgot-password', { method: 'POST', body: formData(f) });
        toast(r.message);
        if (r.resetToken) { const t = document.querySelector('form[data-form="reset"] [name="token"]'); const em = document.querySelector('form[data-form="reset"] [name="email"]'); t.value = r.resetToken; em.value = f.email.value; }
      } catch (e) { showErr('err', e.message); }
    },
    async reset(f) {
      try { await api('/auth/reset-password', { method: 'POST', body: formData(f) }); toast('Password updated. Please sign in.'); location.hash = '#/login'; }
      catch (e) { showErr('err', e.message); }
    },
    filter(f) { state.eventsFilter = formData(f); state.eventsPage = 1; route(); },
    async event(f) {
      const d = formData(f);
      const body = {
        title: d.title, description: d.description, category: d.category, venue: d.venue,
        startUtc: new Date(d.start).toISOString(), endUtc: new Date(d.end).toISOString(), capacity: Number(d.capacity)
      };
      try {
        const id = f.dataset.id;
        await api(id ? '/events/' + id : '/events', { method: id ? 'PUT' : 'POST', body });
        toast(id ? 'Event updated' : 'Draft created - publish it when ready');
        location.hash = '#/manage';
      } catch (e) { showErr('err', e.message); }
    },
    async 'create-user'(f) {
      try { await api('/users', { method: 'POST', body: formData(f) }); toast('User created'); route(); }
      catch (e) { showErr('err', e.message); }
    },
    async profile(f) {
      try {
        const u = await api('/auth/me', { method: 'PUT', body: formData(f) });
        state.user = { ...state.user, fullName: u.fullName };
        sessionStorage.setItem('user', JSON.stringify(state.user));
        renderNav(); toast('Profile saved');
      } catch (e) { showErr('err', e.message); }
    },
    async password(f) {
      try { await api('/auth/change-password', { method: 'POST', body: formData(f) }); f.reset(); toast('Password updated'); }
      catch (e) { showErr('err2', e.message); }
    }
  };

  // ---------------------------------------------------------------- actions
  async function run(fn, success) {
    try { await fn(); if (success) toast(success); await route(); }
    catch (e) { toast(e.message, true); }
  }

  const actions = {
    logout: () => logout(),
    page: (el) => { state.eventsPage = Math.max(1, state.eventsPage + Number(el.dataset.delta)); route(); },
    book: (el) => run(async () => {
      const b = await api('/bookings', { method: 'POST', body: { eventId: el.dataset.id } });
      toast(b.status === 'Confirmed' ? 'Seat confirmed!' : 'Event is full - you are on the waitlist');
    }),
    'cancel-booking': (el) => confirm('Cancel this booking?') && run(async () => {
      await api('/bookings/' + el.dataset.id, { method: 'DELETE' });
      if (el.dataset.back) location.hash = el.dataset.back;
    }, 'Booking cancelled'),
    publish: (el) => run(() => api('/events/' + el.dataset.id + '/publish', { method: 'POST' }), 'Event published'),
    'cancel-event': (el) => confirm('Cancel this event? All bookings will be released and participants notified.') &&
      run(() => api('/events/' + el.dataset.id + '/cancel', { method: 'POST' }), 'Event cancelled'),
    'delete-event': (el) => confirm('Delete this draft permanently?') &&
      run(() => api('/events/' + el.dataset.id, { method: 'DELETE' }), 'Event deleted'),
    'check-in': (el) => run(() => api('/bookings/' + el.dataset.id + '/check-in', { method: 'POST' }), 'Checked in'),
    'cancel-participant': (el) => confirm("Cancel this participant's booking?") &&
      run(() => api('/bookings/' + el.dataset.id, { method: 'DELETE' }), 'Booking cancelled'),
    'toggle-user': (el) => run(() => api('/users/' + el.dataset.id + '/status', { method: 'PUT', body: { isActive: el.dataset.active !== 'true' } }), 'User updated'),
    csv: async (el) => {
      try {
        const res = await api('/reports/events/' + el.dataset.id + '/participants.csv', { raw: true });
        const url = URL.createObjectURL(await res.blob());
        const a = Object.assign(document.createElement('a'), { href: url, download: 'participants.csv' });
        document.body.appendChild(a); a.click(); a.remove(); URL.revokeObjectURL(url);
      } catch (e) { toast(e.message, true); }
    }
  };

  document.addEventListener('click', (e) => { const el = e.target.closest('[data-action]'); if (el) actions[el.dataset.action]?.(el); });
  document.addEventListener('submit', (e) => {
    const f = e.target.closest('form[data-form]');
    if (!f) return;
    e.preventDefault();
    forms[f.dataset.form]?.(f);
  });
  document.addEventListener('change', (e) => {
    const el = e.target.closest('[data-change="role"]');
    if (el) run(() => api('/users/' + el.dataset.id + '/role', { method: 'PUT', body: { role: el.value } }), 'Role updated');
  });
  window.addEventListener('hashchange', route);
  route();
})();
