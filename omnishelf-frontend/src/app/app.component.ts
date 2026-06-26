import { Component } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, CommonModule],
  template: `
    <div class="app-shell">

      <!-- TOP NAVIGATION -->
      <nav class="topnav">
        <div class="topnav__brand">
          <span class="brand-badge">⬡</span>
          <span class="brand-text">OMNI<strong>SHELF</strong><em>LINK</em></span>
        </div>

        <ul class="topnav__links">
          <li><a routerLink="/dispatch" routerLinkActive="active">DISPATCH DESK</a></li>
          <li><a routerLink="/batch"    routerLinkActive="active">BATCH CONFIG</a></li>
          <li><a routerLink="/alerts"   routerLinkActive="active">STOCK ALERTS</a></li>
        </ul>

        <div class="topnav__status">
          <span class="live-dot"></span>
          <span class="live-label">LIVE SYSTEM</span>
          <a routerLink="/dispatch" class="cta-btn">DISPATCH NOW</a>
        </div>
      </nav>

      <!-- PAGE CONTENT -->
      <main class="page-content">
        <router-outlet />
      </main>

    </div>
  `,
  styleUrl: './app.component.scss'
})
export class AppComponent {}
