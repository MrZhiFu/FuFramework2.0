const paths = {
  grid: 'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
  cube: 'M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5M12 12v10M7.5 4.5l9 5',
  down: 'M6 9l6 6 6-6',
  up: 'M6 15l6-6 6 6',
  right: 'M9 6l6 6-6 6',
  left: 'M15 6l-6 6 6 6',
  arrow: 'M4 12h16m-6-6 6 6-6 6',
  next: 'M7 7h10v10M7 17 17 7',
  more: 'M5 12h.01M12 12h.01M19 12h.01',
  box: 'M3 5a1 1 0 0 1 1-1h16a1 1 0 0 1 1 1v11H3zM8 20h8M12 16v4M3 14h18',
  srv: 'M3 4h18v6H3z M3 14h18v6H3z M6 7h2M6 17h2',
  stack: 'M2 7l10-5 10 5-10 5zM2 12l10 5 10-5M2 17l10 5 10-5',
  horn: 'M3 9h5l12-5v16L8 15H3zM8 9v6M5 15l1 6h4l-1-5',
  home: 'M3 10l9-8 9 8v11h-7v-7h-4v7H3z',
  search: 'M18 10a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0M16 16l5 5',
  branch: 'M6 3v12m0 0c0-6 12-2 12-9M9 18a3 3 0 1 1-6 0 3 3 0 1 1 6 0M21 5a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
  user: 'M15 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0M3 21a8 7 0 0 1 16 0M18 5q4 3 0 6M20 15l2 4',
  pulse: 'M2 12h5l3-9 4 18 3-9h5',
  stats: 'M4 20V9h3v11zM10 20V4h3v16zM16 20v-8h3v8z',
  shield: 'M12 2l8 3v7q0 6-8 10-8-4-8-10V5zM8 12l3 3 5-6',
  history: 'M3 11a9 9 0 1 1 2 7 M3 5v6h6M12 7v5l3 2',
  bell: 'M4 17h16l-2-4V9a6 6 0 0 0-12 0v4zM10 20q2 3 4 0M12 2V1',
  refresh: 'M3 12a9 9 0 0 1 16-6l2 3M21 4v5h-5M21 13a9 9 0 0 1-16 5l-2-3M3 20v-5h5',
  plus: 'M12 4v16M4 12h16',
  filter: 'M3 7h5m4 0h9M3 17h10m4 0h4M12 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0M17 17a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
  check: 'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M8 12l3 3 5-6',
  moon: 'M21 14A9 9 0 1 1 10 3q-2 12 11 11',
  panel: 'M3 4h18v16H3zM9 4v16',
  alert: 'M12 3l10 17H2zM12 9v4M12 17v.1',
  send: 'M13 5q3-3 8-2 0 5-3 8l-7 6-5-5zM10 8H5l-3 4h4M15 14v5l-4 3v-5M3 21l3-3M15 8h1',
  database: 'M4 6a8 3 0 1 0 16 0 8 3 0 1 0-16 0M4 6v12a8 3 0 1 0 16 0V6M4 12a8 3 0 1 0 16 0',
  dev: 'M8 7l-5 5 5 5M16 7l5 5-5 5M14 4l-4 16',
  flag: 'M5 22V3q3-2 7 0t8 0v11q-4 2-8 0t-7 0',
  file: 'M5 2h9l5 5v15H5zM14 2v5h5M8 12h8m-8 4h6',
  lab: 'M8 3h8M10 3v7L3 20a1 1 0 0 0 1 1h16a1 1 0 0 0 1-1l-7-10V3M8 14h8',
  cloud: 'M6 18a4 4 0 1 1 0-8 6 6 0 0 1 12-1 4.5 4.5 0 1 1 0 9z',
  x: 'M6 6l12 12M6 18 18 6',
};
export const icon = (k) =>
  k
    ? '<svg class="ic" fill="none" stroke="currentColor" viewBox="0 0 24 24" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path ' +
      (k === 'more' ? 'stroke-width="3.4"' : '') +
      ' d="' +
      paths[k] +
      '"/></svg>'
    : '';

Object.assign(paths, {
  sun: 'M17 12a5 5 0 1 1-10 0 5 5 0 1 1 10 0M12 1v2M12 21v2M1 12h2M21 12h2M4 4l1.6 1.6M18 18l2 2M4 20l2-2M18 6l2-2',
  star: 'M12 2l3 6 7 1-5 5 1.2 7-6.2-3.4L5.8 21 7 14 2 9l7-1Z',
  paint: 'M12 3a9 9 0 1 0 0 18c4 0-1-7 5-7s5-11-5-11M6 11h1M9 7h1M14 7h1M17 10h1',
});
function landscape() {
  let seed = 58;
  const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  function trees(x, y, len, n, c) {
    return Array.from({ length: n }, (_, i) => {
      let h = 6 + 17 * rnd(),
        t = i / n;
      return (
        '<use href="#pine" transform="translate(' +
        (x + t * len) +
        ' ' +
        (y + Math.sin(t * 7) * 6 + rnd() * 12) +
        ') scale(' +
        h / 21 +
        ')" fill="' +
        c +
        '"/>'
      );
    }).join('');
  }
  function fort(x, y, s, c) {
    return (
      '<g transform="translate(' +
      x +
      ' ' +
      y +
      ') scale(' +
      s +
      ')" fill="' +
      c +
      '"><path d="M-50 0v-20h10v-5h6v5h7v-5h6v5h12v-6h9v6h11v-5h8v5h8v-5h9v5h13V0Z"/>' +
      [-41, -20, 0, 21, 41]
        .map((n, i) => {
          let y = [-30, -47, -75, -53, -35][i];
          return (
            '<g transform="translate(' +
            n +
            ' ' +
            y +
            ')"><path d="M-8 0h16v' +
            -y +
            'H-8Z"/><path d="M-12 0L0 -22 12 0Z"/><path stroke="' +
            c +
            '" d="M0 -20v-13"/><path d="M0 -33l14 4-14 3z"/><path fill="#f9d594" d="M-4 6h2v5h-2zM2 6h2v5H2zM-4 15h2v4h-2z"/></g>'
          );
        })
        .join('') +
      '<path d="M-6 0v-9a6 6 0 1 1 12 0V0" fill="#adc4ab"/></g>'
    );
  }
  return (
    '<div class="land"><svg viewBox="0 0 1440 220" preserveAspectRatio="xMidYMid slice"><defs><linearGradient id="air"><stop stop-color="#f8f4e7"/><stop offset=".62" stop-color="#f5eed8"/><stop offset="1" stop-color="#c9e0d4"/></linearGradient><linearGradient id="veil"><stop stop-color="#f6f3e7"/><stop offset=".46" stop-color="#f6f3e7" stop-opacity=".2"/><stop offset=".72" stop-color="#fbebbf" stop-opacity="0"/></linearGradient><path id="pine" d="M-6 0l4-8h-3l4-7h-2l3-8 3 8H1l4 7H2l4 8Z"/></defs><path fill="url(#air)" d="M0 0h1440v220H0Z"/><circle cx="951" cy="94" r="66" fill="#edbf77"/><circle cx="951" cy="94" r="77" fill="none" stroke="#cbaa73" stroke-opacity=".57"/><path d="M424 79h210l72-13 60 10h102l72 6H424M900 58h88l70-13 49 10h65l-29 6H900" fill="#fff9e9" opacity=".74"/><path fill="#c2d6c2" d="M0 170 420 130 534 85 644 130 731 100 769 103 887 44 976 100 1032 84 1148 108 1300 48 1440 90V220H0Z"/><path fill="#e8e8cc" d="M748 119 887 44 852 83 814 89ZM887 44 918 92 942 102Z"/><path fill="#94b6a7" d="M0 206 404 143 531 160 696 91 827 139 913 115 980 135 1103 87 1199 128 1399 26 1440 34V220H0Z"/><path fill="#729788" d="M386 210 624 158 740 165 834 146 945 164 1022 138 1123 147 1190 113 1273 143 1440 58V220H0Z"/><path fill="#cbdac3" d="M600 161h526l-129 15 199 32H646Z"/><path fill="#f4e2ad" d="M790 161h228l-131 5h81l-56 5h39l-54 10 16-12-64-2 34-3Z"/>' +
    fort(1111, 134, 0.94, '#386962') +
    trees(1014, 141, 218, 47, '#427367') +
    '<path d="M926 181l79-32 36-4 42-17 58-2 24 11 113-6 82 1 80-20v108H926Z" fill="#427367"/>' +
    trees(664, 177, 160, 32, '#719787') +
    '<path fill="#577f71" d="M215 220 470 180 584 183 705 165 804 179 950 204 1120 220Z"/>' +
    trees(1222, 135, 235, 95, '#23584e') +
    '<path fill="#23584e" d="M1073 210 1245 131 1339 136 1440 91v129Z"/>' +
    trees(1311, 112, 148, 60, '#23584e') +
    Array.from(
      { length: 18 },
      (_, i) =>
        '<use href="#pine" transform="translate(' +
        (1260 + i * 12) +
        ' ' +
        (178 - 3 * i) +
        ') scale(' +
        (1 + rnd() * 3) +
        ')" fill="#204e47"/>',
    ).join('') +
    '<path d="M740 60q5-2 9 3 3-6 9-5m20-18q6-2 10 3 5-7 11-6m-36 34q3-2 6 1 3-5 7-4m225-18q3-1 6 2 3-5 8-3" fill="none" stroke="#426d62" stroke-width="1.6"/><path fill="url(#veil)" d="M0 0h1440v220H0Z"/></svg>'
  );
}

export function mountains(night) {
  let land = landscape(),
    colors = [
      'f8f4e7',
      'f5eed8',
      'c9e0d4',
      'edbf77',
      'cbaa73',
      'fff9e9',
      'c2d6c2',
      'e8e8cc',
      '94b6a7',
      '729788',
      'cbdac3',
      'f4e2ad',
      '386962',
      '427367',
      '577f71',
      '719787',
      '23584e',
      '204e47',
      '426d62',
      'f6f3e7',
      'fbebbf',
    ];
  let hues = night
    ? [
        '242342',
        '393763',
        '1a2049',
        'ffd690',
        'f7c471',
        'c4bbd3',
        '515185',
        '8080b9',
        '434676',
        '383b65',
        '6d669c',
        'fff2b1',
        '191e41',
        '24284d',
        '383864',
        '36396a',
        '151b39',
        '121934',
        '252647',
        '22243e',
        '8371e9',
      ]
    : [
        'f0edff',
        'e8e4ff',
        'd3e2fd',
        'ffc680',
        'daa871',
        'fff9f1',
        'c4c4ef',
        'eae6fe',
        'a0a4df',
        '888bcd',
        'd0d9f3',
        'fff2cb',
        '48488f',
        '6268ad',
        '8285ce',
        '8b8fd9',
        '373871',
        '303462',
        '534d83',
        'eeedff',
        'f8e2ff',
      ];
  colors.forEach((c, i) => (land = land.replaceAll('#' + c, '#' + hues[i])));
  return land + '</div>';
}
export const brand =
  '<div class="brand"><svg viewBox="0 0 32 32"><path fill="var(--accent)" d="M2 3h29l-5 7H10v8l-8 9z"/><path fill="#998aff" d="M13 13h11l-5 7h-6L5 30H2v-2z"/></svg>FuFramework<small>ADMIN</small></div>';
export function crest(i) {
  const ink = ['#326d60', '#5355a0', '#a25d3f', '#18796f', '#734d5e', '#47767c'][i % 6];
  const glyph = ['stack', 'dev', 'lab', 'cube', 'shield', 'flag'][i % 6];
  return (
    '<svg viewBox="0 0 44 50" class="seal"><path fill="' +
    ink +
    '" d="M2 1h40v35L22 49 2 36Z"/><path stroke="#ffebb6" opacity=".75" stroke-width=".8" fill="none" d="M5 4h34v30L22 45 5 34Z"/><path transform="translate(10 10)" d="' +
    paths[glyph] +
    '" fill="none" stroke="#ffe9bf" stroke-width="1.7" stroke-linejoin="round"/><path fill="#ffebb6" d="M22 35l2 2-2 2-2-2z"/></svg>'
  );
}
