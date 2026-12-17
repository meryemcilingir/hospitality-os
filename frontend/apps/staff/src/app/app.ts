import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DemoNoticeComponent } from '@hos/staff/shell';

@Component({
  selector: 'hos-root',
  imports: [RouterOutlet, DemoNoticeComponent],
  templateUrl: './app.html',
  styleUrl: './app.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {}
